namespace GVAL.CarLoc.Models;

public class Debt
{
    public int Id { get; set; }
    public int RentalId { get; set; }
    public Rental Rental { get; set; } = null!;
    public int FinalInvoiceId { get; set; }
    public Invoice FinalInvoice { get; set; } = null!;
    public decimal InitialAmountUsd { get; set; }
    public decimal BalanceUsd { get; set; }
    public DateTime OpenedAt { get; set; }
    public DateTime? SettledAt { get; set; }
}
