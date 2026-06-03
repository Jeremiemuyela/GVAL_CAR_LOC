namespace GVAL.CarLoc.Services;



/// <summary>Résumé chiffré pour l’écran Rapports, l’impression et l’export Excel.</summary>

public sealed class ActivityReportSummary

{

    public int InvoiceCount { get; init; }



    public decimal AcomptesEncaissesUsd { get; init; }

    public decimal ReglementsDetteEncaissesUsd { get; init; }

    public decimal TotalEncaisseUsd { get; init; }



    public decimal VolumeFacturesUsd { get; init; }

    public decimal NouvellesDettesInitialUsd { get; init; }

    public decimal EncoursDettesUsd { get; init; }



    public decimal FinalesNetFactureUsd { get; init; }

    public decimal FinalesNetPartBaseUsd { get; init; }

    public decimal FinalesNetPartPenaliteUsd { get; init; }

    public decimal BasesBrutesFinalesUsd { get; init; }

    public decimal PenalitesBrutesFinalesUsd { get; init; }



    public decimal CreanceBaseUsd { get; init; }

    public decimal CreancePenaliteUsd { get; init; }

    public decimal ReglementsDetteSurBaseUsd { get; init; }

    public decimal ReglementsDetteSurPenaliteUsd { get; init; }

    public decimal ReglementsDetteHorsCloturesPeriodeUsd { get; init; }



    public int CompletedRentals { get; init; }

    public int FinalesAvecRetardCount { get; init; }

}

