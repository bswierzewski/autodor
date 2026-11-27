using System.Text.Json.Serialization;

namespace Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Responses;

public class AdvanceInvoices
{
    [JsonPropertyName("entities")]
    public List<AdvanceInvoice> Entities { get; set; } = [];
}

public class AdvanceInvoice
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("services")]
    public List<AdvanceInvoiceItem> Services { get; set; } = [];
}

public class AdvanceInvoiceItem
{
    [JsonPropertyName("id")]
    public int Id { get; set; }
}
