using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Filters;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Requests;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Responses;
using Refit;

namespace Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client;

/// <summary>
/// Defines the InFakt HTTP API endpoints used by the invoicing module.
/// </summary>
public interface IInFaktHttpClient
{
    /// <summary>
    /// Enqueues asynchronous invoice creation in InFakt.
    /// </summary>
    [Post("/async/invoices.json")]
    Task<InvoiceProcessingResponse> CreateInvoiceAsync(
        [Body] InvoiceRoot invoice,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the current status of an asynchronous invoice creation task.
    /// </summary>
    [Get("/async/invoices/status/{taskReferenceNumber}.json")]
    Task<InvoiceProcessingResponse> GetInvoiceProcessingStatusAsync(
        string taskReferenceNumber,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches for advance invoices with the given number issued to the given NIP.
    /// </summary>
    [Get("/advance_invoices.json")]
    Task<AdvanceInvoices> FindAdvanceInvoicesAsync(
        [AliasAs("q[number_eq]")] string number,
        [AliasAs("q[client_tax_code_eq]")] string clientTaxCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Enqueues asynchronous creation of a final invoice. Its status is read with
    /// <see cref="GetInvoiceProcessingStatusAsync"/>.
    /// </summary>
    [Post("/async/final_invoices.json")]
    Task<InvoiceProcessingResponse> CreateFinalInvoiceAsync(
        [Body] FinalInvoiceRoot invoice,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a client in InFakt.
    /// </summary>
    [Post("/clients.json")]
    Task<Models.Responses.Client> CreateClientAsync(
        [Body] ClientRoot client,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets an InFakt client by identifier.
    /// </summary>
    [Get("/clients/{clientId}.json")]
    Task<Models.Responses.Client> GetClientAsync(
        int clientId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing InFakt client.
    /// </summary>
    [Put("/clients/{clientId}.json")]
    Task<Models.Responses.Client> UpdateClientAsync(
        int clientId,
        [Body] ClientRoot client,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches for InFakt clients using the supplied filter.
    /// </summary>
    [Get("/clients.json")]
    Task<Clients> GetClientsAsync(
        [Body] ClientSearchQuery searchQuery,
        CancellationToken cancellationToken = default);
}
