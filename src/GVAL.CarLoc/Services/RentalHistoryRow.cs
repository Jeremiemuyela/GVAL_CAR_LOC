namespace GVAL.CarLoc.Services;

/// <summary>Ligne d’historique d’une location clôturée.</summary>
public sealed class RentalHistoryRow
{
    public int RentalId { get; init; }
    public DateTime ClosedAt { get; init; }
    public string ClientName { get; init; } = string.Empty;
    public string VehicleModel { get; init; } = string.Empty;
    public string LicensePlate { get; init; } = string.Empty;
    public int PlannedDays { get; init; }
    public int ExtraDays { get; init; }
    public decimal DailyRateUsd { get; init; }
    public decimal TotalGlobalUsd { get; init; }
    public decimal EncaisseUsd { get; init; }
    public decimal SoldeDetteUsd { get; init; }
    public string CashierName { get; init; } = string.Empty;
    public string DebtStatus { get; init; } = string.Empty;
}
