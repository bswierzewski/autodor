using System.Text.Json.Serialization;

namespace Autodor.Modules.Invoicing.Infrastructure.Invoicing.Infakt.Client.Models.Requests;

/// <summary>
/// Final invoice root wrapper.
/// </summary>
/// <param name="FinalInvoice"></param>
public record FinalInvoiceRoot([property: JsonPropertyName("final_invoice")] FinalInvoice FinalInvoice);

/// <summary>
/// Final invoice settling advance invoices. Unset optional fields are omitted
/// so that InFakt fills them from the client and account settings.
/// </summary>
public class FinalInvoice
{
    [JsonPropertyName("number")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Number { get; set; }

    [JsonPropertyName("client_id")]
    public required int ClientId { get; set; }

    /// <summary>
    /// Identifier of the last advance invoice of the settled series.
    /// </summary>
    [JsonPropertyName("previous_advance_id")]
    public required int PreviousAdvanceId { get; set; }

    [JsonPropertyName("invoice_date")]
    public required string InvoiceDate { get; set; }

    [JsonPropertyName("sale_date")]
    public required string SaleDate { get; set; }

    [JsonPropertyName("payment_date")]
    public required string PaymentDate { get; set; }

    [JsonPropertyName("payment_method")]
    public required string PaymentMethod { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }

    /// <summary>
    /// At least one item must have <see cref="InvoiceItem.RelatedId"/> set,
    /// otherwise InFakt silently replaces all items with the advance invoice items.
    /// </summary>
    [JsonPropertyName("services")]
    public required IReadOnlyList<InvoiceItem> Services { get; set; }
}
