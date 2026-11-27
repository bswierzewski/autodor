using Autodor.Modules.Invoicing.Domain.ValueObjects;

namespace Autodor.Modules.Invoicing.Domain.Aggregates;

public record Invoice
{
    public int? Number { get; init; }

    /// <summary>
    /// Number of the last advance invoice settled by this invoice. When set, a final invoice is issued.
    /// </summary>
    public string? AdvanceInvoiceNumber { get; init; }

    public required DateOnly IssueDate { get; init; }
    public required DateOnly SaleDate { get; init; }
    public DateOnly PaymentDue { get; init; }
    public string PaymentMethod { get; init; } = "transfer";
    public string PlaceOfIssue { get; init; } = "Leszno";
    public string Notes { get; init; } = "";
    public required Contractor Contractor { get; init; }
    public required IReadOnlyList<InvoiceItem> Items { get; init; }
    public decimal TotalNet => Items.Sum(i => i.TotalNet);
    public decimal TotalVat => Items.Sum(i => i.VatAmount);
    public decimal TotalGross => Items.Sum(i => i.TotalGross);
};
