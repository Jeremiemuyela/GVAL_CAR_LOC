using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Services;

public static class RentalHistoryBuilder
{
    public static async Task<List<RentalHistoryRow>> BuildAsync(
        AppDbContext db,
        int? restrictToUserId = null,
        DateTime? closedFrom = null,
        DateTime? closedTo = null,
        string? search = null)
    {
        var query = db.Rentals
            .AsNoTracking()
            .Include(r => r.Client)
            .Include(r => r.Vehicle)
            .Include(r => r.CreatedBy)
            .Where(r => r.Status == RentalStatus.Completed && r.ActualEndDate.HasValue);

        if (restrictToUserId.HasValue)
        {
            var uid = restrictToUserId.Value;
            var rentalIdsWithMyInvoice = db.Invoices
                .Where(i => i.IssuedByUserId == uid)
                .Select(i => i.RentalId);
            query = query.Where(r => r.CreatedByUserId == uid || rentalIdsWithMyInvoice.Contains(r.Id));
        }

        if (closedFrom.HasValue)
        {
            var from = closedFrom.Value.Date;
            query = query.Where(r => r.ActualEndDate!.Value >= from);
        }

        if (closedTo.HasValue)
        {
            var toExclusive = closedTo.Value.Date.AddDays(1);
            query = query.Where(r => r.ActualEndDate!.Value < toExclusive);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r =>
                r.Client.FullName.Contains(term) ||
                r.Vehicle.BrandModel.Contains(term) ||
                r.Vehicle.LicensePlate.Contains(term));
        }

        var rentals = await query
            .OrderByDescending(r => r.ActualEndDate)
            .ThenByDescending(r => r.Id)
            .ToListAsync();

        if (rentals.Count == 0)
            return [];

        var rentalIds = rentals.Select(r => r.Id).ToList();

        var invoiceRows = await db.Invoices.AsNoTracking()
            .Where(i => rentalIds.Contains(i.RentalId))
            .Select(i => new { i.RentalId, i.Kind, i.TotalAmountUsd, i.BaseAmountUsd, i.PenaltyAmountUsd, i.PlannedDays, i.ExtraDays })
            .ToListAsync();

        var debtRows = await db.Debts.AsNoTracking()
            .Where(d => rentalIds.Contains(d.RentalId))
            .Select(d => new { d.RentalId, d.BalanceUsd, d.SettledAt })
            .ToListAsync();

        var invoicesByRental = invoiceRows.GroupBy(i => i.RentalId).ToDictionary(g => g.Key, g => g.ToList());
        var debtByRental = debtRows.ToDictionary(d => d.RentalId);

        var rows = new List<RentalHistoryRow>(rentals.Count);
        foreach (var r in rentals)
        {
            invoicesByRental.TryGetValue(r.Id, out var invs);
            invs ??= [];

            var encaisse = invs.Sum(i => i.TotalAmountUsd);
            var final = invs.FirstOrDefault(i => i.Kind == InvoiceKind.Finale);
            decimal totalGlobal;
            int plannedDays;
            int extraDays;

            if (final != null)
            {
                totalGlobal = final.BaseAmountUsd + final.PenaltyAmountUsd;
                plannedDays = final.PlannedDays;
                extraDays = final.ExtraDays;
            }
            else if (r.ActualEndDate.HasValue)
            {
                (plannedDays, extraDays, _, _, totalGlobal) = RentalBilling.Compute(
                    r.StartDate, r.PlannedEndDate, r.ActualEndDate.Value, r.DailyRateUsd);
            }
            else
            {
                plannedDays = extraDays = 0;
                totalGlobal = encaisse;
            }

            decimal solde = 0m;
            string debtStatus;
            if (debtByRental.TryGetValue(r.Id, out var debt))
            {
                solde = debt.BalanceUsd;
                debtStatus = solde > 0m ? "Dette ouverte" : "Dette soldée";
            }
            else
            {
                debtStatus = "Soldée";
            }

            var cashier = string.IsNullOrWhiteSpace(r.CreatedBy?.DisplayName)
                ? r.CreatedBy?.Username ?? "—"
                : r.CreatedBy.DisplayName;

            rows.Add(new RentalHistoryRow
            {
                RentalId = r.Id,
                ClosedAt = r.ActualEndDate!.Value,
                ClientName = r.Client.FullName,
                VehicleModel = r.Vehicle.BrandModel,
                LicensePlate = r.Vehicle.LicensePlate,
                PlannedDays = plannedDays,
                ExtraDays = extraDays,
                DailyRateUsd = r.DailyRateUsd,
                TotalGlobalUsd = totalGlobal,
                EncaisseUsd = encaisse,
                SoldeDetteUsd = solde,
                CashierName = cashier,
                DebtStatus = debtStatus
            });
        }

        return rows;
    }
}
