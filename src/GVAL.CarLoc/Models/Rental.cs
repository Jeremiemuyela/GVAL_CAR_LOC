namespace GVAL.CarLoc.Models;

public class Rental
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public int VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;
    public DateTime StartDate { get; set; }
    public DateTime PlannedEndDate { get; set; }
    public DateTime? ActualEndDate { get; set; }
    public decimal DailyRateUsd { get; set; }
    public RentalStatus Status { get; set; }
    public int CreatedByUserId { get; set; }
    public AppUser CreatedBy { get; set; } = null!;
    public List<Invoice> Invoices { get; set; } = new();
}
