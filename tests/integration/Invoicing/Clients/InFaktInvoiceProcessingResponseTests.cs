using System.Text.Json;
using Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Responses;

namespace Autodor.Tests.Integration.Invoicing.Clients;

public class InFaktInvoiceProcessingResponseTests
{
    [Theory]
    [InlineData("""{"services":["Pierwszy","Drugi"]}""", "services", new[] { "Pierwszy", "Drugi" })]
    [InlineData("""{"status":"Faktura już została opłacona."}""", "status", new[] { "Faktura już została opłacona." })]
    [InlineData("\"Wewnętrzny błąd serwera.\"", "base", new[] { "Wewnętrzny błąd serwera." })]
    public void Deserialize_WithSupportedErrorFormat_ShouldReadMessages(string errors, string field, string[] messages)
    {
        var response = Deserialize($$"""{"processing_code":422,"invoice_errors":{{errors}}}""");

        response.InvoiceErrors.Should().ContainSingle().Which.Key.Should().Be(field);
        response.InvoiceErrors![field].Should().Equal(messages);
    }

    [Theory]
    [InlineData("""{"processing_code":201}""")]
    [InlineData("""{"processing_code":201,"invoice_errors":null}""")]
    public void Deserialize_WithoutErrors_ShouldLeaveErrorsEmpty(string json)
    {
        Deserialize(json).InvoiceErrors.Should().BeNull();
    }

    private static InvoiceProcessingResponse Deserialize(string json) =>
        JsonSerializer.Deserialize<InvoiceProcessingResponse>(json)!;
}
