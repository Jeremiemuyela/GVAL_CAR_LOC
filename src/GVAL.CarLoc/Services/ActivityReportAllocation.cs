using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Services;

/// <summary>Ventilation des règlements de dette entre part base et part pénalité (imputation base d’abord).</summary>
public static class ActivityReportAllocation
{
    /// <summary>
    /// Locations dont une facture finale a été émise dans la période (dettes nées à ces clôtures uniquement).
    /// </summary>
    public static async Task<HashSet<int>> GetRentalIdsWithFinaleIssuedInPeriodAsync(
        AppDbContext db,
        DateTime start,
        DateTime end,
        int? restrictToIssuerId)
    {
        var finalsQuery = db.Invoices.Where(i =>
            i.Kind == InvoiceKind.Finale &&
            i.IssuedAt >= start &&
            i.IssuedAt < end);
        if (restrictToIssuerId.HasValue)
            finalsQuery = finalsQuery.Where(i => i.IssuedByUserId == restrictToIssuerId.Value);

        var ids = await finalsQuery.Select(i => i.RentalId).Distinct().ToListAsync();
        return ids.ToHashSet();
    }

    /// <summary>
    /// Règlements de la période imputés base / pénalité, uniquement sur les dettes liées aux clôtures de la période.
    /// Les paiements sur des dettes ouvertes lors d’une clôture antérieure ne sont pas inclus.
    /// </summary>
    public static async Task<(decimal ReglementsSurBaseUsd, decimal ReglementsSurPenaliteUsd)>
        SumReglementSplitForPeriodClosuresAsync(
            AppDbContext db,
            DateTime start,
            DateTime end,
            int? restrictToIssuerId)
    {
        var cohortRentalIds = await GetRentalIdsWithFinaleIssuedInPeriodAsync(db, start, end, restrictToIssuerId);
        if (cohortRentalIds.Count == 0)
            return (0m, 0m);

        var reglementsInPeriodQuery = db.Invoices.Where(i =>
            i.Kind == InvoiceKind.ReglementDette &&
            i.IssuedAt >= start &&
            i.IssuedAt < end &&
            cohortRentalIds.Contains(i.RentalId));
        if (restrictToIssuerId.HasValue)
            reglementsInPeriodQuery =
                reglementsInPeriodQuery.Where(i => i.IssuedByUserId == restrictToIssuerId.Value);

        var rentalIds = await reglementsInPeriodQuery.Select(i => i.RentalId).Distinct().ToListAsync();
        if (rentalIds.Count == 0)
            return (0m, 0m);

        var debts = await db.Debts.AsNoTracking()
            .Include(d => d.FinalInvoice)
            .Where(d => rentalIds.Contains(d.RentalId))
            .ToListAsync();

        var debtByRental = debts
            .GroupBy(d => d.RentalId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.OpenedAt).First());

        var allReglements = await db.Invoices.AsNoTracking()
            .Where(i => rentalIds.Contains(i.RentalId) && i.Kind == InvoiceKind.ReglementDette)
            .OrderBy(i => i.IssuedAt)
            .ThenBy(i => i.Id)
            .Select(i => new { i.Id, i.RentalId, i.TotalAmountUsd, i.IssuedAt, i.IssuedByUserId })
            .ToListAsync();

        decimal reglBase = 0m, reglPenalty = 0m;

        foreach (var rentalId in rentalIds)
        {
            if (!debtByRental.TryGetValue(rentalId, out var debt) || debt.FinalInvoice == null)
                continue;

            var fin = debt.FinalInvoice;
            if (fin.IssuedAt < start || fin.IssuedAt >= end)
                continue;

            RentalBilling.SplitFinalNetIntoBaseAndPenalty(
                fin.BaseAmountUsd, fin.PenaltyAmountUsd, fin.TotalAmountUsd,
                out var outstandingBase, out var outstandingPenalty);

            foreach (var r in allReglements.Where(x => x.RentalId == rentalId))
            {
                var (toBase, toPenalty) = RentalBilling.SplitPaymentBaseFirst(
                    r.TotalAmountUsd, outstandingBase, outstandingPenalty);
                outstandingBase -= toBase;
                outstandingPenalty -= toPenalty;

                if (r.IssuedAt < start || r.IssuedAt >= end)
                    continue;
                if (restrictToIssuerId.HasValue && r.IssuedByUserId != restrictToIssuerId.Value)
                    continue;

                reglBase += toBase;
                reglPenalty += toPenalty;
            }
        }

        return (reglBase, reglPenalty);
    }
}
