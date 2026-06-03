namespace GVAL.CarLoc.Services;

public sealed class CashierReportRow
{
    public string CashierName { get; init; } = string.Empty;
    public int InvoiceCount { get; init; }
    public decimal VolumeFacturesUsd { get; init; }
    public decimal EncaissementsUsd { get; init; }
    public decimal AcomptesUsd { get; init; }
    public decimal FinalesUsd { get; init; }
    public decimal ReglementsDetteUsd { get; init; }
    public decimal NouvellesDettesUsd { get; init; }
    public decimal EncoursDettesUsd { get; init; }
    public decimal CreanceBaseUsd { get; init; }
    public decimal CreancePenaliteUsd { get; init; }
}
