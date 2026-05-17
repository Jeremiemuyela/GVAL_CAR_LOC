namespace GVAL.CarLoc.Models;

public class Invoice
{
    public int Id { get; set; }
    public int RentalId { get; set; }
    public Rental Rental { get; set; } = null!;
    public InvoiceKind Kind { get; set; } = InvoiceKind.Finale;
    public DateTime IssuedAt { get; set; }
    public int PlannedDays { get; set; }
    public int ExtraDays { get; set; }
    public decimal BaseAmountUsd { get; set; }
    public decimal PenaltyAmountUsd { get; set; }
    public decimal TotalAmountUsd { get; set; }
    public string? Notes { get; set; }
    /// <summary>Si vrai, les montants ne sont pas réécrits par le recalcul automatique au démarrage.</summary>
    public bool ManualOverride { get; set; }
    public int IssuedByUserId { get; set; }
    public AppUser IssuedBy { get; set; } = null!;
    public string TypeLibelle => Kind switch
    {
        InvoiceKind.Acompte => "Acompte",
        InvoiceKind.Finale => "Finale",
        InvoiceKind.ReglementDette => "Règlement dette",
        _ => Kind.ToString()
    };
}
