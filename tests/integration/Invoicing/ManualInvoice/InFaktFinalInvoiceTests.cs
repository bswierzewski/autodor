using System.Text.Json;
using Autodor.Modules.Invoicing.Domain.ValueObjects;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Filters;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Requests;
using BuildingBlocks.Core.Exceptions;
using Moq;
using Invoice = Autodor.Modules.Invoicing.Domain.Aggregates.Invoice;
using InvoiceItem = Autodor.Modules.Invoicing.Domain.ValueObjects.InvoiceItem;
using Responses = Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Responses;

namespace Autodor.Tests.Integration.Invoicing.ManualInvoice;

public class InFaktFinalInvoiceTests
{
    private const string AdvanceNumber = "2/ZAL/11/2026";
    private const string Nip = "1176224556";

    private readonly Mock<IInFaktHttpClient> _client = new();
    private FinalInvoice? _sent;

    public InFaktFinalInvoiceTests()
    {
        _client.Setup(x => x.GetClientsAsync(It.IsAny<ClientSearchQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Responses.Clients { Entities = [] });
        _client.Setup(x => x.CreateClientAsync(It.IsAny<ClientRoot>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Responses.Client { Id = 7 });
        _client.Setup(x => x.FindAdvanceInvoicesAsync(AdvanceNumber, Nip, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Responses.AdvanceInvoices
            {
                Entities = [new() { Id = 100, Services = [new() { Id = 501 }, new() { Id = 502 }] }]
            });
        _client.Setup(x => x.CreateFinalInvoiceAsync(It.IsAny<FinalInvoiceRoot>(), It.IsAny<CancellationToken>()))
            .Callback((FinalInvoiceRoot root, CancellationToken _) => _sent = root.FinalInvoice)
            .ReturnsAsync(new Responses.InvoiceProcessingResponse { ProcessingCode = 201 });
    }

    [Fact]
    public async Task CreateInvoiceAsync_WithAdvance_ShouldLinkOnlyFirstItemAndSettleAdvance()
    {
        await CreateAsync();

        _sent.Should().NotBeNull();
        _sent!.PreviousAdvanceId.Should().Be(100);
        _sent.ClientId.Should().Be(7);
        _sent.Services.Select(item => item.RelatedId).Should().Equal(501, null);
        _client.Verify(x => x.CreateInvoiceAsync(It.IsAny<InvoiceRoot>(), It.IsAny<CancellationToken>()), Times.Never);

        var json = JsonSerializer.Serialize(new FinalInvoiceRoot(_sent));
        json.Split("\"related_id\"").Should().HaveCount(2);
        json.Should().NotContain("\"number\":null").And.NotContain("bank_");
    }

    [Fact]
    public async Task CreateInvoiceAsync_WhenAdvanceNotFoundForContractor_ShouldNotCreateInvoice()
    {
        _client.Setup(x => x.FindAdvanceInvoicesAsync(AdvanceNumber, Nip, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Responses.AdvanceInvoices());

        var action = CreateAsync;

        var exception = await action.Should().ThrowAsync<ValidationException>();
        exception.Which.Errors["advanceInvoiceNumber"].Single().Should().Contain("Nie znaleziono");
        _client.Verify(x => x.CreateFinalInvoiceAsync(It.IsAny<FinalInvoiceRoot>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateInvoiceAsync_WhenInFaktRejects_ShouldReturnItsReason()
    {
        _client.Setup(x => x.CreateFinalInvoiceAsync(It.IsAny<FinalInvoiceRoot>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Responses.InvoiceProcessingResponse
            {
                ProcessingCode = 422,
                InvoiceErrors = new() { ["base"] = ["Dla danych zaliczek istnieje już faktura końcowa"] }
            });

        var action = CreateAsync;

        var exception = await action.Should().ThrowAsync<ValidationException>();
        exception.Which.Errors["advanceInvoiceNumber"].Single().Should().Contain("istnieje już faktura końcowa");
    }

    [Fact]
    public async Task CreateInvoiceAsync_WhenProcessingIsPending_ShouldCheckStatusUntilCreated()
    {
        _client.Setup(x => x.CreateFinalInvoiceAsync(It.IsAny<FinalInvoiceRoot>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Responses.InvoiceProcessingResponse { ProcessingCode = 100, TaskReferenceNumber = "task" });
        _client.SetupSequence(x => x.GetInvoiceProcessingStatusAsync("task", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Responses.InvoiceProcessingResponse { ProcessingCode = 140 })
            .ReturnsAsync(new Responses.InvoiceProcessingResponse { ProcessingCode = 201 });

        await CreateAsync();

        _client.Verify(x => x.GetInvoiceProcessingStatusAsync("task", It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task CreateInvoiceAsync_WhenRegularInvoiceIsRejected_ShouldThrowWithReason()
    {
        _client.Setup(x => x.CreateInvoiceAsync(It.IsAny<InvoiceRoot>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Responses.InvoiceProcessingResponse
            {
                ProcessingCode = 422,
                InvoiceErrors = new() { ["number"] = ["jest zajęty"] }
            });

        var action = () => CreateWithAdvanceAsync(null);

        await action.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("InFakt odrzucił fakturę. Powód: number: jest zajęty");
    }

    private Task CreateAsync() => CreateWithAdvanceAsync(AdvanceNumber);

    private Task CreateWithAdvanceAsync(string? advanceNumber) => new InFaktInvoiceService(_client.Object).CreateInvoiceAsync(new Invoice
    {
        AdvanceInvoiceNumber = advanceNumber,
        IssueDate = new DateOnly(2026, 11, 26),
        SaleDate = new DateOnly(2026, 11, 26),
        PaymentDue = new DateOnly(2026, 12, 10),
        Contractor = new Contractor(
            Name: "Test Company",
            City: "Warsaw",
            Street: "Testowa 1",
            NIP: Nip,
            ZipCode: "00-001",
            Email: ""),
        Items =
        [
            new InvoiceItem { Name = "Produkt 1", Quantity = 1, UnitPrice = 100m },
            new InvoiceItem { Name = "Produkt 2", Quantity = 3, UnitPrice = 19.99m }
        ]
    });
}
