using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc.Views;

public partial class DashboardView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly SessionService _session;
    private readonly bool _isAdmin;

    private enum RevenuePeriodKind
    {
        All,
        MonthToDate,
        YearToDate,
        Last30Days,
    }

    public DashboardView(IServiceProvider services)
    {
        InitializeComponent();
        _services = services;
        _session = services.GetRequiredService<SessionService>();
        _isAdmin = _session.IsAdmin;
        if (!_isAdmin)
        {
            DashboardIntroText.Text = "Vue opérationnelle.";
            RevenuePeriodFilter.Visibility = Visibility.Collapsed;
            Grid.SetColumnSpan(RevenueCardHeaderText, 2);
            RevenueCardHeaderText.Text = "Mes factures (aujourd’hui)";
        }
        else
        {
            RevenuePeriodFilter.ItemsSource = new[]
            {
                new KeyValuePair<RevenuePeriodKind, string>(RevenuePeriodKind.All, "Toutes périodes"),
                new KeyValuePair<RevenuePeriodKind, string>(RevenuePeriodKind.MonthToDate, "Mois en cours"),
                new KeyValuePair<RevenuePeriodKind, string>(RevenuePeriodKind.YearToDate, "Année en cours"),
                new KeyValuePair<RevenuePeriodKind, string>(RevenuePeriodKind.Last30Days, "30 derniers jours"),
            };
            RevenuePeriodFilter.DisplayMemberPath = "Value";
            RevenuePeriodFilter.SelectedValuePath = "Key";
            RevenuePeriodFilter.SelectedValue = RevenuePeriodKind.All;
            RevenuePeriodFilter.SelectionChanged += async (_, _) =>
            {
                if (!IsLoaded || RevenuePeriodFilter.SelectedValue is not RevenuePeriodKind)
                    return;
                await RefreshRevenueAsync();
            };
        }

        Loaded += async (_, _) =>
        {
            var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
            await using var db = await factory.CreateDbContextAsync();
            if (!ViewAsync.StillHere(this))
                return;

            var now = DateTime.Now;
            var clientsTotal = await db.Clients.CountAsync();
            if (!ViewAsync.StillHere(this))
                return;

            var clientsIndividu = await db.Clients.CountAsync(c => c.Kind == ClientKind.Individu);
            if (!ViewAsync.StillHere(this))
                return;

            var clientsEntreprise = await db.Clients.CountAsync(c => c.Kind == ClientKind.Entreprise);
            if (!ViewAsync.StillHere(this))
                return;

            var createdRows = await db.Clients.Select(c => c.CreatedAt).ToListAsync();
            if (!ViewAsync.StillHere(this))
                return;

            var newThisMonth = createdRows.Count(d => IsInCalendarMonth(d, now));

            ClientsCount.Text = clientsTotal.ToString();
            ClientsIndividus.Text = clientsIndividu.ToString();
            ClientsEntreprises.Text = clientsEntreprise.ToString();
            ClientsNewThisMonth.Text = newThisMonth.ToString();
            if (!ViewAsync.StillHere(this))
                return;

            // "Désactivé" et "supprimé" sont deux états différents.
            // Les supprimés ne doivent pas être comptabilisés dans la flotte.
            var inactiveFleet = await db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Disabled);
            if (!ViewAsync.StillHere(this))
                return;

            var activeVehicleIds = await db.Vehicles
                .Where(v => v.Status == VehicleStatus.Active)
                .Select(v => v.Id)
                .ToListAsync();
            if (!ViewAsync.StillHere(this))
                return;

            var rentedVehicleIds = await db.Rentals
                .Where(r => r.Status == RentalStatus.Active)
                .Join(
                    db.Vehicles.Where(v => v.Status != VehicleStatus.Deleted),
                    r => r.VehicleId,
                    v => v.Id,
                    (r, _) => r.VehicleId)
                .Distinct()
                .ToListAsync();
            if (!ViewAsync.StillHere(this))
                return;

            var rentedSet = rentedVehicleIds.ToHashSet();
            var availableCount = activeVehicleIds.Count(id => !rentedSet.Contains(id));
            var onRentalVehicleCount = activeVehicleIds.Count(id => rentedSet.Contains(id));

            VehiclesCount.Text = activeVehicleIds.Count.ToString();
            VehiclesAvailable.Text = availableCount.ToString();
            VehiclesOnRental.Text = onRentalVehicleCount.ToString();
            VehiclesInactive.Text = inactiveFleet.ToString();
            if (!ViewAsync.StillHere(this))
                return;

            var activeRentalCount = await db.Rentals.CountAsync(r => r.Status == RentalStatus.Active);
            if (!ViewAsync.StillHere(this))
                return;

            var distinctClientsActive = await db.Rentals
                .Where(r => r.Status == RentalStatus.Active)
                .Select(r => r.ClientId)
                .Distinct()
                .CountAsync();
            if (!ViewAsync.StillHere(this))
                return;

            var completedCount = await db.Rentals.CountAsync(r => r.Status == RentalStatus.Completed);
            if (!ViewAsync.StillHere(this))
                return;

            var cancelledCount = await db.Rentals.CountAsync(r => r.Status == RentalStatus.Cancelled);
            if (!ViewAsync.StillHere(this))
                return;

            var rentalsAll = await db.Rentals.CountAsync();
            if (!ViewAsync.StillHere(this))
                return;

            ActiveRentals.Text = activeRentalCount.ToString();
            RentalsDistinctClients.Text = distinctClientsActive.ToString();
            RentalsCompleted.Text = completedCount.ToString();
            RentalsCancelled.Text = cancelledCount.ToString();
            RentalsTotalAll.Text = rentalsAll.ToString();
            if (!ViewAsync.StillHere(this))
                return;

            await RefreshRevenueAsync();
        };
    }

    private static bool IsInCalendarMonth(DateTime value, DateTime nowLocal)
    {
        var d = value.Kind == DateTimeKind.Utc
            ? value.ToLocalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Local);

        return d.Year == nowLocal.Year && d.Month == nowLocal.Month;
    }

    private static bool IsInPeriod(DateTime issuedAt, RevenuePeriodKind period, DateTime nowLocal)
    {
        var d = issuedAt.Kind == DateTimeKind.Utc
            ? issuedAt.ToLocalTime()
            : DateTime.SpecifyKind(issuedAt, DateTimeKind.Local);

        return period switch
        {
            RevenuePeriodKind.All => true,
            RevenuePeriodKind.MonthToDate => d.Year == nowLocal.Year && d.Month == nowLocal.Month,
            RevenuePeriodKind.YearToDate => d.Year == nowLocal.Year,
            RevenuePeriodKind.Last30Days => d.Date >= nowLocal.Date.AddDays(-29),
            _ => true,
        };
    }

    private async Task RefreshRevenueAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var now = DateTime.Now;
        List<(InvoiceKind Kind, decimal BaseAmountUsd, decimal PenaltyAmountUsd, decimal TotalAmountUsd)> filtered;

        if (_isAdmin)
        {
            if (RevenuePeriodFilter.SelectedValue is not RevenuePeriodKind periodKind)
                return;

            // SQLite + EF : filtrage période côté client (cohérent avec l’existant).
            var rows = await db.Invoices
                .Select(i => new
                {
                    i.IssuedAt,
                    i.Kind,
                    i.BaseAmountUsd,
                    i.PenaltyAmountUsd,
                    i.TotalAmountUsd,
                })
                .ToListAsync();
            if (!ViewAsync.StillHere(this))
                return;

            filtered = rows
                .Where(r => IsInPeriod(r.IssuedAt, periodKind, now))
                .Select(r => (r.Kind, r.BaseAmountUsd, r.PenaltyAmountUsd, r.TotalAmountUsd))
                .ToList();
        }
        else
        {
            var uid = _session.CurrentUser?.Id ?? 0;
            if (uid < 1)
                return;

            var start = DateTime.Today;
            var end = start.AddDays(1);
            var cashierRows = await db.Invoices
                .Where(i => i.IssuedAt >= start && i.IssuedAt < end && i.IssuedByUserId == uid)
                .Select(i => new
                {
                    i.Kind,
                    i.BaseAmountUsd,
                    i.PenaltyAmountUsd,
                    i.TotalAmountUsd
                })
                .ToListAsync();
            if (!ViewAsync.StillHere(this))
                return;

            filtered = cashierRows
                .Select(r => (r.Kind, r.BaseAmountUsd, r.PenaltyAmountUsd, r.TotalAmountUsd))
                .ToList();
        }

        var total = filtered.Sum(r => r.TotalAmountUsd);
        var acomptes = filtered.Where(r => r.Kind == InvoiceKind.Acompte).Sum(r => r.TotalAmountUsd);
        var finales = filtered.Where(r => r.Kind == InvoiceKind.Finale).Sum(r => r.TotalAmountUsd);
        var reglDette = filtered.Where(r => r.Kind == InvoiceKind.ReglementDette).Sum(r => r.TotalAmountUsd);
        var baseSum = filtered.Sum(r => r.BaseAmountUsd);
        var penalties = filtered.Sum(r => r.PenaltyAmountUsd);
        var count = filtered.Count;

        RevenueTotal.Text = $"{total:N0} $";
        RevenueInvoiceCount.Text = count == 0
            ? (_isAdmin ? "Aucune facture sur cette période" : "Aucune facture aujourd’hui")
            : $"{count} facture{(count > 1 ? "s" : "")}";
        RevenueAcomptes.Text = $"{acomptes:N0} $";
        RevenueFinales.Text = $"{finales:N0} $";
        RevenueReglementsDette.Text = $"{reglDette:N0} $";
        RevenueBase.Text = $"{baseSum:N0} $";
        RevenuePenalties.Text = $"{penalties:N0} $";
    }
}
