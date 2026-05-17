using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Services;

/// <summary>Ventilation des règlements de dette entre part base et part pénalité (imputation base d’abord).</summary>
public static class ActivityReportAllocation
{
    public static (decimal ReglementsSurBaseUsd, decimal ReglementsSurPenaliteUsd) SumReglementSplitInPeriod(
        AppDbContext db,
        DateTime start,
        DateTime end,
        int? restrictToIssuerId)
    {
        var reglementsInPeriodQuery = db.Invoices.Where(i =>
            i.Kind == InvoiceKind.ReglementDette &&
            i.IssuedAt >= start &&
            i.IssuedAt < end);
        if (restrictToIssuerId.HasValue)
            reglementsInPeriodQuery =
                reglementsInPeriodQuery.Where(i => i.IssuedByUserId == restrictToIssuerId.Value);

        var rentalIds = reglementsInPeriodQuery.Select(i => i.RentalId).Distinct().ToList();
        if (rentalIds.Count == 0)
            return (0m, 0m);

        var debts = db.Debts.AsNoTracking()
            .Include(d => d.FinalInvoice)
            .Where(d => rentalIds.Contains(d.RentalId))
            .ToList()
            .GroupBy(d => d.RentalId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.OpenedAt).First());

        var allReglements = db.Invoices.AsNoTracking()
            .Where(i => rentalIds.Contains(i.RentalId) && i.Kind == InvoiceKind.ReglementDette)
            .OrderBy(i => i.IssuedAt)
            .ThenBy(i => i.Id)
            .Select(i => new { i.Id, i.RentalId, i.TotalAmountUsd, i.IssuedAt, i.IssuedByUserId })
            .ToList();

        decimal reglBase = 0m, reglPenalty = 0m;

        foreach (var rentalId in rentalIds)
        {
            if (!debts.TryGetValue(rentalId, out var debt) || debt.FinalInvoice == null)
                continue;

            var fin = debt.FinalInvoice;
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
