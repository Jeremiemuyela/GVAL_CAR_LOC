using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Services;

/// <summary>Construit le résumé chiffré des rapports d’activité (écran, impression, Excel).</summary>
public static class ActivityReportBuilder
{
    public static Task<ActivityReportSummary> BuildAsync(
        AppDbContext db,
        DateTime localStartInclusive,
        DateTime localEndExclusive,
        int? restrictToIssuerId) =>
        BuildAsync(db, localStartInclusive, localEndExclusive, restrictToIssuerId, null);

    public static async Task<ActivityReportSummary> BuildAsync(
        AppDbContext db,
        DateTime localStartInclusive,
        DateTime localEndExclusive,
        int? restrictToIssuerId,
        int? filterSingleCashierIdForAdminGrid)
    {
        var (startUtc, endUtc) = ReportPeriodHelper.ToUtcRange(localStartInclusive, localEndExclusive);

        var invoicesQuery = db.Invoices.Where(i => i.IssuedAt >= startUtc && i.IssuedAt < endUtc);
        if (restrictToIssuerId.HasValue)
            invoicesQuery = invoicesQuery.Where(i => i.IssuedByUserId == restrictToIssuerId.Value);
        else if (filterSingleCashierIdForAdminGrid.HasValue)
            invoicesQuery = invoicesQuery.Where(i => i.IssuedByUserId == filterSingleCashierIdForAdminGrid.Value);

        var invoiceRows = await invoicesQuery
            .Select(i => new { i.Kind, i.TotalAmountUsd, i.PenaltyAmountUsd, i.BaseAmountUsd, i.ExtraDays })
            .ToListAsync();

        var acomptes = invoiceRows.Where(i => i.Kind == InvoiceKind.Acompte).Sum(i => i.TotalAmountUsd);
        var finalesRows = invoiceRows.Where(i => i.Kind == InvoiceKind.Finale).ToList();
        var finalesNet = finalesRows.Sum(i => i.TotalAmountUsd);
        var reglements = invoiceRows.Where(i => i.Kind == InvoiceKind.ReglementDette).Sum(i => i.TotalAmountUsd);

        decimal netPartBase = 0m, netPartPenalite = 0m;
        foreach (var row in finalesRows)
        {
            RentalBilling.SplitFinalNetIntoBaseAndPenalty(row.BaseAmountUsd, row.PenaltyAmountUsd, row.TotalAmountUsd,
                out var nb, out var np);
            netPartBase += nb;
            netPartPenalite += np;
        }

        var issuerForAllocation = restrictToIssuerId ?? filterSingleCashierIdForAdminGrid;
        var (reglBase, reglPenalite) =
            await ActivityReportAllocation.SumReglementSplitForPeriodClosuresAsync(
                db, startUtc, endUtc, issuerForAllocation);
        var creanceBase = Math.Max(0m, netPartBase - reglBase);
        var creancePenalite = Math.Max(0m, netPartPenalite - reglPenalite);
        var reglHorsClotures = Math.Max(0m, reglements - reglBase - reglPenalite);

        var (nouvellesDettes, encours) =
            await SumDebtAmountsAsync(db, startUtc, endUtc, restrictToIssuerId ?? filterSingleCashierIdForAdminGrid);

        var completed = await CountCompletedRentalsAsync(
            db, localStartInclusive, localEndExclusive, restrictToIssuerId ?? filterSingleCashierIdForAdminGrid);

        return new ActivityReportSummary
        {
            InvoiceCount = invoiceRows.Count,
            AcomptesEncaissesUsd = acomptes,
            ReglementsDetteEncaissesUsd = reglements,
            TotalEncaisseUsd = acomptes + reglements,
            VolumeFacturesUsd = acomptes + nouvellesDettes,
            NouvellesDettesInitialUsd = nouvellesDettes,
            EncoursDettesUsd = encours,
            FinalesNetFactureUsd = finalesNet,
            FinalesNetPartBaseUsd = netPartBase,
            FinalesNetPartPenaliteUsd = netPartPenalite,
            CreanceBaseUsd = creanceBase,
            CreancePenaliteUsd = creancePenalite,
            ReglementsDetteSurBaseUsd = reglBase,
            ReglementsDetteSurPenaliteUsd = reglPenalite,
            ReglementsDetteHorsCloturesPeriodeUsd = reglHorsClotures,
            FinalesAvecRetardCount = finalesRows.Count(i => i.ExtraDays > 0),
            PenalitesBrutesFinalesUsd = finalesRows.Sum(i => i.PenaltyAmountUsd),
            BasesBrutesFinalesUsd = finalesRows.Sum(i => i.BaseAmountUsd),
            CompletedRentals = completed
        };
    }

    public static async Task<IReadOnlyList<CashierReportRow>> BuildCashierRowsAsync(
        AppDbContext db,
        DateTime localStartInclusive,
        DateTime localEndExclusive,
        int? onlyCashierUserId = null)
    {
        var (startUtc, endUtc) = ReportPeriodHelper.ToUtcRange(localStartInclusive, localEndExclusive);

        var issuerIds = await db.Invoices
            .Where(i => i.IssuedAt >= startUtc && i.IssuedAt < endUtc)
            .Join(db.Users.Where(u => u.Role == UserRole.Caissier || u.Role == UserRole.Admin),
                i => i.IssuedByUserId,
                u => u.Id,
                (i, u) => new { u.Id, Name = string.IsNullOrWhiteSpace(u.DisplayName) ? u.Username : u.DisplayName })
            .Distinct()
            .ToListAsync();

        if (onlyCashierUserId.HasValue)
            issuerIds = issuerIds.Where(x => x.Id == onlyCashierUserId.Value).ToList();

        var rows = new List<CashierReportRow>();
        foreach (var issuer in issuerIds.OrderBy(x => x.Name))
        {
            var s = await BuildAsync(db, localStartInclusive, localEndExclusive, null, issuer.Id);
            rows.Add(new CashierReportRow
            {
                CashierName = issuer.Name,
                InvoiceCount = s.InvoiceCount,
                VolumeFacturesUsd = s.VolumeFacturesUsd,
                EncaissementsUsd = s.TotalEncaisseUsd,
                AcomptesUsd = s.AcomptesEncaissesUsd,
                FinalesUsd = s.FinalesNetFactureUsd,
                ReglementsDetteUsd = s.ReglementsDetteEncaissesUsd,
                NouvellesDettesUsd = s.NouvellesDettesInitialUsd,
                EncoursDettesUsd = s.EncoursDettesUsd,
                CreanceBaseUsd = s.CreanceBaseUsd,
                CreancePenaliteUsd = s.CreancePenaliteUsd
            });
        }

        return rows.OrderByDescending(r => r.VolumeFacturesUsd).ThenBy(r => r.CashierName).ToList();
    }

    private static async Task<(decimal NouvellesDettesInitialUsd, decimal EncoursDettesUsd)> SumDebtAmountsAsync(
        AppDbContext db, DateTime startUtc, DateTime endUtc, int? restrictToIssuerId)
    {
        var debtsOpened = db.Debts.Where(d => d.OpenedAt >= startUtc && d.OpenedAt < endUtc);
        if (restrictToIssuerId.HasValue)
        {
            var uid = restrictToIssuerId.Value;
            debtsOpened = debtsOpened.Where(d =>
                db.Invoices.Any(inv => inv.Id == d.FinalInvoiceId && inv.IssuedByUserId == uid));
        }

        var nouvelles = await debtsOpened.SumAsync(d => d.InitialAmountUsd);

        var openDebts = db.Debts.Where(d => d.BalanceUsd > 0m);
        if (restrictToIssuerId.HasValue)
        {
            var uid = restrictToIssuerId.Value;
            openDebts = openDebts.Where(d =>
                db.Invoices.Any(inv => inv.Id == d.FinalInvoiceId && inv.IssuedByUserId == uid));
        }

        var encours = await openDebts.SumAsync(d => d.BalanceUsd);
        return (nouvelles, encours);
    }

    private static async Task<int> CountCompletedRentalsAsync(
        AppDbContext db,
        DateTime localStartInclusive,
        DateTime localEndExclusive,
        int? restrictToIssuerId)
    {
        var completed = await db.Rentals
            .Where(r => r.Status == RentalStatus.Completed && r.ActualEndDate.HasValue)
            .Select(r => new { r.Id, r.ActualEndDate })
            .ToListAsync();

        var inPeriod = completed
            .Where(r => ReportPeriodHelper.IsLocalDateInRange(
                r.ActualEndDate!.Value, localStartInclusive, localEndExclusive))
            .Select(r => r.Id)
            .ToHashSet();

        if (inPeriod.Count == 0)
            return 0;

        if (!restrictToIssuerId.HasValue)
            return inPeriod.Count;

        var issuer = restrictToIssuerId.Value;
        var (startUtc, endUtc) = ReportPeriodHelper.ToUtcRange(localStartInclusive, localEndExclusive);
        var linked = await db.Invoices
            .Where(i => inPeriod.Contains(i.RentalId) &&
                        i.IssuedAt >= startUtc &&
                        i.IssuedAt < endUtc &&
                        i.IssuedByUserId == issuer)
            .Select(i => i.RentalId)
            .Distinct()
            .CountAsync();
        return linked;
    }
}
