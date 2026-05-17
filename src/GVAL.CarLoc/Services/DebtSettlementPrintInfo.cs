using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Services;

/// <summary>Contexte d’impression / traçabilité pour une facture « Règlement dette ».</summary>
public sealed class DebtSettlementPrintInfo
{
    public int RentalId { get; init; }
    public DateTime RentalStart { get; init; }
    public DateTime RentalPlannedEnd { get; init; }
    public DateTime? RentalActualEnd { get; init; }
    public decimal RentalDailyRateUsd { get; init; }

    public int FinalInvoiceId { get; init; }
    public DateTime FinalInvoiceIssuedAt { get; init; }
    public int FinalPlannedDays { get; init; }
    public int FinalExtraDays { get; init; }
    public decimal FinalBaseUsd { get; init; }
    public decimal FinalPenaltyUsd { get; init; }
    public decimal FinalContractTotalUsd { get; init; }
    public decimal FinalNetOnInvoiceUsd { get; init; }
    public decimal AcomptesAvantClotureUsd { get; init; }

    public decimal DetteInitialeUsd { get; init; }
    public DateTime DetteOuverteLe { get; init; }

    /// <summary>Somme des règlements dette enregistrés avant ce document (exclut ce reçu).</summary>
    public decimal ReglementsAnterieursCumulUsd { get; init; }
    public decimal SoldeDuAvantCePaiementUsd { get; init; }
    public decimal MontantEncaisseSurCeDocumentUsd { get; init; }
    /// <summary>Reste dû après ce paiement (0 si dette soldée).</summary>
    public decimal NetAPayerUlterieurementUsd { get; init; }

    public static async Task<DebtSettlementPrintInfo?> LoadAsync(AppDbContext db, Invoice reglementInvoice,
        CancellationToken ct = default)
    {
        if (reglementInvoice.Kind != InvoiceKind.ReglementDette)
            return null;

        var rentalId = reglementInvoice.RentalId;

        var debt = await db.Debts
            .AsNoTracking()
            .Include(d => d.FinalInvoice)
            .Where(d => d.RentalId == rentalId)
            .OrderByDescending(d => d.OpenedAt)
            .FirstOrDefaultAsync(ct);

        if (debt?.FinalInvoice == null)
            return null;

        var rental = await db.Rentals
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == rentalId, ct);
        if (rental == null)
            return null;

        var fin = debt.FinalInvoice;
        var acomptes = await db.Invoices.AsNoTracking()
            .Where(i => i.RentalId == rentalId && i.Kind == InvoiceKind.Acompte)
            .SumAsync(i => i.TotalAmountUsd, ct);

        var reglementsAvant = await db.Invoices.AsNoTracking()
            .Where(i => i.RentalId == rentalId
                        && i.Kind == InvoiceKind.ReglementDette
                        && (i.IssuedAt < reglementInvoice.IssuedAt
                            || (i.IssuedAt == reglementInvoice.IssuedAt && i.Id < reglementInvoice.Id)))
            .SumAsync(i => i.TotalAmountUsd, ct);

        var soldeAvant = debt.InitialAmountUsd - reglementsAvant;
        var pay = reglementInvoice.TotalAmountUsd;
        var netApres = Math.Max(0m, soldeAvant - pay);
        var contractTotal = fin.BaseAmountUsd + fin.PenaltyAmountUsd;

        return new DebtSettlementPrintInfo
        {
            RentalId = rentalId,
            RentalStart = rental.StartDate,
            RentalPlannedEnd = rental.PlannedEndDate,
            RentalActualEnd = rental.ActualEndDate,
            RentalDailyRateUsd = rental.DailyRateUsd,
            FinalInvoiceId = fin.Id,
            FinalInvoiceIssuedAt = fin.IssuedAt,
            FinalPlannedDays = fin.PlannedDays,
            FinalExtraDays = fin.ExtraDays,
            FinalBaseUsd = fin.BaseAmountUsd,
            FinalPenaltyUsd = fin.PenaltyAmountUsd,
            FinalContractTotalUsd = contractTotal,
            FinalNetOnInvoiceUsd = fin.TotalAmountUsd,
            AcomptesAvantClotureUsd = acomptes,
            DetteInitialeUsd = debt.InitialAmountUsd,
            DetteOuverteLe = debt.OpenedAt,
            ReglementsAnterieursCumulUsd = reglementsAvant,
            SoldeDuAvantCePaiementUsd = soldeAvant,
            MontantEncaisseSurCeDocumentUsd = pay,
            NetAPayerUlterieurementUsd = netApres
        };
    }

    /// <summary>Construit les notes au moment de l’enregistrement (facture sans Id encore attribué).</summary>
    public static string BuildNotesForNewPayment(
        Debt debt,
        Rental rental,
        Client cl,
        Vehicle v,
        Invoice finalInvoice,
        decimal acomptesAvantClotureUsd,
        decimal pay,
        decimal soldeApresPaiementUsd)
    {
        var dejaRegle = debt.InitialAmountUsd - debt.BalanceUsd;
        var soldeAvant = debt.BalanceUsd;
        var contractTotal = finalInvoice.BaseAmountUsd + finalInvoice.PenaltyAmountUsd;
        var netApres = soldeApresPaiementUsd;

        return
            "— ORIGINE DE LA DETTE — " +
            $"Location n° {rental.Id} (retour effectif : {(rental.ActualEndDate.HasValue ? rental.ActualEndDate.Value.ToString("dd/MM/yyyy") : "—")}). " +
            $"Client : {cl.FullName}. Véhicule : {v.LicensePlate} — {v.BrandModel}. " +
            $"Période : du {rental.StartDate:dd/MM/yyyy} au {rental.PlannedEndDate:dd/MM/yyyy} (fin prévue), tarif journalier {rental.DailyRateUsd:N2} $. " +
            $"Facture finale n° {finalInvoice.Id} du {finalInvoice.IssuedAt:dd/MM/yyyy HH:mm} : " +
            $"{finalInvoice.PlannedDays} j. prévus, {finalInvoice.ExtraDays} j. supplémentaires, " +
            $"montant de base {finalInvoice.BaseAmountUsd:N2} $, pénalité {finalInvoice.PenaltyAmountUsd:N2} $, " +
            $"total contractuel (base + pénalité) {contractTotal:N2} $. " +
            $"Acomptes encaissés avant clôture : {acomptesAvantClotureUsd:N2} $. " +
            $"Net facturé à la clôture (créance ouvrant la dette) : {finalInvoice.TotalAmountUsd:N2} $ " +
            $"(dette initiale enregistrée : {debt.InitialAmountUsd:N2} $ le {debt.OpenedAt:dd/MM/yyyy HH:mm}). " +
            "— CE RÈGLEMENT — " +
            $"Montant encaissé sur ce document : {pay:N2} $. " +
            $"Cumul des règlements dette avant ce paiement : {dejaRegle:N2} $. " +
            $"Solde dû avant ce paiement : {soldeAvant:N2} $. " +
            (netApres <= 0m
                ? "NET À PAYER ULTÉRIEUREMENT : 0,00 $ (dette soldée avec ce règlement)."
                : $"NET À PAYER ULTÉRIEUREMENT : {netApres:N2} $ (reste dû sur cette dette).");
    }
}
