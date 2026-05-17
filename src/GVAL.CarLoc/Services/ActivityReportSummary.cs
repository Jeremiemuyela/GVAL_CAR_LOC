namespace GVAL.CarLoc.Services;

/// <summary>Résumé chiffré pour l’écran Rapports, l’impression et l’export Excel.</summary>
public sealed class ActivityReportSummary
{
    public int InvoiceCount { get; init; }
    /// <summary>Montants encaissés via factures d’acompte (période).</summary>
    public decimal AcomptesEncaissesUsd { get; init; }
    /// <summary>Montants encaissés via règlements de dette (période).</summary>
    public decimal ReglementsDetteEncaissesUsd { get; init; }
    /// <summary>Acomptes + règlements dette (trésorerie directe liée aux factures).</summary>
    public decimal TotalEncaisseUsd { get; init; }
    /// <summary>Net porté par les factures finales émises en période (reste à la clôture).</summary>
    public decimal FinalesNetFactureUsd { get; init; }
    /// <summary>Part du net issue de la base contractuelle après acomptes (acomptes imputés à la base en premier).</summary>
    public decimal FinalesNetPartBaseUsd { get; init; }
    /// <summary>Part du net issue de la pénalité après acomptes (même règle d’imputation).</summary>
    public decimal FinalesNetPartPenaliteUsd { get; init; }
    /// <summary>Somme des montants de toutes les factures émises sur la période (tous types).</summary>
    public decimal VolumeFacturesUsd { get; init; }
    /// <summary>Somme des montants de base sur les factures finales de la période.</summary>
    public decimal SommeBasesContractuellesUsd { get; init; }
    /// <summary>Somme des bases contractuelles (finales) − acomptes encaissés (période).</summary>
    public decimal CreanceBaseFormuleUsd { get; init; }
    /// <summary>Règlements de dette de la période imputés à la part base (base d’abord).</summary>
    public decimal ReglementsDetteSurBaseUsd { get; init; }
    /// <summary>Règlements de dette de la période imputés à la part pénalité.</summary>
    public decimal ReglementsDetteSurPenaliteUsd { get; init; }
    /// <summary>Somme des pénalités (finales) − règlements de dette sur pénalités (période).</summary>
    public decimal CreancePenaliteFormuleUsd { get; init; }
    public int CompletedRentals { get; init; }
    public int FinalesAvecRetardCount { get; init; }
    /// <summary>Somme des montants de pénalité enregistrés sur les factures finales (brut, avant répartition par les acomptes).</summary>
    public decimal PenalitesSurFinalesUsd { get; init; }
}
