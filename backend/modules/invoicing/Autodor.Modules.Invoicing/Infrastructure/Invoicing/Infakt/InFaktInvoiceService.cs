using Autodor.Modules.Invoicing.Domain.Aggregates;
using Autodor.Modules.Invoicing.Domain.ValueObjects;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Filters;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Extensions;
using BuildingBlocks.Core.Exceptions;
using InFaktClient = Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Responses.Client;
using InvoiceProcessingResponse = Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Responses.InvoiceProcessingResponse;

namespace Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt;

public class InFaktInvoiceService(IInFaktHttpClient httpClient) : IInvoiceService
{
    // InFakt API final status codes for invoice processing
    private const int InvoiceCreatedCode = 201;
    private const int InvoiceCreationFailedCode = 422;

    // InFakt API processing codes for invoice processing (pending)
    private const int ProcessingQueuedCode = 100;
    private const int ProcessingWaitingCode = 120;
    private const int ProcessingInProgressCode = 140;

    private const int MaxStatusChecks = 30;
    private static readonly TimeSpan StatusCheckDelay = TimeSpan.FromSeconds(1);

    public async Task CreateInvoiceAsync(Invoice invoice, CancellationToken cancellationToken = default)
    {
        // Upsert client (ensure it exists in InFakt system and is up to date)
        var clientId = await UpsertClientAsync(invoice.Contractor, cancellationToken);

        if (invoice.AdvanceInvoiceNumber is { } advanceInvoiceNumber)
            await CreateFinalInvoiceAsync(invoice, advanceInvoiceNumber, clientId, cancellationToken);
        else
            await CreateRegularInvoiceAsync(invoice, cancellationToken);
    }

    private async Task<int> UpsertClientAsync(Contractor contractor, CancellationToken cancellationToken)
    {
        var searchQuery = new ClientSearchQuery
        {
            Filter = new ClientSearchFilter { NipEq = contractor.NIP }
        };

        var clients = await httpClient.GetClientsAsync(searchQuery, cancellationToken);
        var existingClient = clients.Entities.FirstOrDefault(client => client.Id.HasValue);

        if (existingClient is null)
        {
            var createdClient = await httpClient.CreateClientAsync(new(contractor.ToInFaktClient()), cancellationToken);

            return createdClient.Id
                ?? throw new InvalidOperationException("InFakt nie zwrócił identyfikatora utworzonego klienta.");
        }

        var clientId = existingClient.Id!.Value;

        if (RequiresUpdate(existingClient, contractor))
            await httpClient.UpdateClientAsync(clientId, new(contractor.ToInFaktClient()), cancellationToken);

        return clientId;
    }

    private static bool RequiresUpdate(
        InFaktClient existingClient,
        Contractor contractor)
    {
        return !string.Equals(existingClient.CompanyName, contractor.Name, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(existingClient.Street, contractor.Street, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(existingClient.City, contractor.City, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(existingClient.PostalCode, contractor.ZipCode, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(existingClient.Nip, contractor.NIP, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(existingClient.Email, contractor.Email, StringComparison.OrdinalIgnoreCase);
    }

    private async Task CreateRegularInvoiceAsync(Invoice invoice, CancellationToken cancellationToken)
    {
        // InFakt links the invoice to the client by NIP
        var response = await httpClient.CreateInvoiceAsync(new(invoice.ToInFaktInvoice()), cancellationToken);

        await EnsureCreatedAsync(
            response,
            reason => new InvalidOperationException($"InFakt odrzucił fakturę. Powód: {reason}"),
            cancellationToken);
    }

    private async Task CreateFinalInvoiceAsync(
        Invoice invoice,
        string advanceInvoiceNumber,
        int clientId,
        CancellationToken cancellationToken)
    {
        // InFakt does not verify that the advance belongs to the client, so search by NIP as well
        var advances = await httpClient.FindAdvanceInvoicesAsync(
            advanceInvoiceNumber,
            invoice.Contractor.NIP,
            cancellationToken);

        var advance = advances.Entities.FirstOrDefault()
            ?? throw FinalInvoiceError(
                $"Nie znaleziono w InFakt faktury zaliczkowej {advanceInvoiceNumber} dla NIP {invoice.Contractor.NIP}.");

        var finalInvoice = invoice.ToInFaktFinalInvoice(clientId, advance.Id, advance.Services[0].Id);
        var response = await httpClient.CreateFinalInvoiceAsync(new(finalInvoice), cancellationToken);

        // ValidationException keeps the InFakt rejection reason visible to the user outside development
        await EnsureCreatedAsync(
            response,
            reason => FinalInvoiceError($"InFakt odrzucił fakturę końcową. Powód: {reason}"),
            cancellationToken);
    }

    private static ValidationException FinalInvoiceError(string message) =>
        new(new Dictionary<string, string[]> { ["advanceInvoiceNumber"] = [message] });

    private async Task EnsureCreatedAsync(
        InvoiceProcessingResponse response,
        Func<string, Exception> rejectionException,
        CancellationToken cancellationToken)
    {
        if (IsPending(response.ProcessingCode))
            response = await WaitForInvoiceProcessingAsync(response.TaskReferenceNumber, cancellationToken);

        switch (response.ProcessingCode)
        {
            case InvoiceCreatedCode:
                return;

            case InvoiceCreationFailedCode:
                throw rejectionException(ExtractErrorDetails(response));

            default:
                throw new InvalidOperationException(
                    $"InFakt zwrócił nieznany status: " +
                    $"{response.ProcessingDescription ?? "brak opisu"} " +
                    $"(kod: {response.ProcessingCode}).");
        }
    }

    private async Task<InvoiceProcessingResponse> WaitForInvoiceProcessingAsync(
        string? taskReferenceNumber,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(taskReferenceNumber))
            throw new InvalidOperationException("InFakt nie zwrócił numeru referencyjnego zadania tworzenia faktury.");

        for (var check = 1; check <= MaxStatusChecks; check++)
        {
            var response = await httpClient.GetInvoiceProcessingStatusAsync(
                taskReferenceNumber,
                cancellationToken);

            if (!IsPending(response.ProcessingCode))
                return response;

            if (check < MaxStatusChecks)
                await Task.Delay(StatusCheckDelay, cancellationToken);
        }

        throw new TimeoutException(
            $"InFakt nie zakończył tworzenia faktury po {MaxStatusChecks} sprawdzeniach. " +
            $"Zadanie: {taskReferenceNumber}.");
    }

    private static bool IsPending(int processingCode) =>
        processingCode is ProcessingQueuedCode or ProcessingWaitingCode or ProcessingInProgressCode;

    private static string ExtractErrorDetails(InvoiceProcessingResponse response)
    {
        if (response.InvoiceErrors is { Count: > 0 })
        {
            var errors = response.InvoiceErrors.SelectMany(error =>
                error.Value.Select(message => $"{error.Key}: {message}"));

            return string.Join("; ", errors);
        }

        return response.ProcessingDescription ?? "Nieznany błąd walidacji.";
    }
}
