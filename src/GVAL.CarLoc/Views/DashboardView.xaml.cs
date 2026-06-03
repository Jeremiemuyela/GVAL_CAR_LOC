using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static GVAL.CarLoc.Services.ReportPeriodHelper;

namespace GVAL.CarLoc.Views;

public partial class DashboardView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly SessionService _session;
    private readonly bool _isAdmin;

    public DashboardView(IServiceProvider services)
    {
        InitializeComponent();
        _services = services;
        _session = services.GetRequiredService<SessionService>();
        _isAdmin = _session.IsAdmin;

        if (_isAdmin)
        {
            AdminPanel.Visibility = Visibility.Visible;
            AdminPeriodFilter.ItemsSource = new[]
            {
                new KeyValuePair<DashboardPeriodKind, string>(DashboardPeriodKind.MonthToDate, "Mois en cours"),
                new KeyValuePair<DashboardPeriodKind, string>(DashboardPeriodKind.YearToDate, "Année en cours"),
                new KeyValuePair<DashboardPeriodKind, string>(DashboardPeriodKind.Last30Days, "30 derniers jours"),
                new KeyValuePair<DashboardPeriodKind, string>(DashboardPeriodKind.All, "Tout"),
            };
            AdminPeriodFilter.DisplayMemberPath = "Value";
            AdminPeriodFilter.SelectedValuePath = "Key";
            AdminPeriodFilter.SelectedValue = DashboardPeriodKind.MonthToDate;
            AdminPeriodFilter.SelectionChanged += async (_, _) =>
            {
                if (!IsLoaded || AdminPeriodFilter.SelectedValue is not DashboardPeriodKind)
                    return;
                await RefreshAdminFinancialsAsync();
            };
        }
        else
        {
            DashboardTitle.Text = "Ma caisse";
            CashierPanel.Visibility = Visibility.Visible;
        }

        Loaded += async (_, _) => await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (_isAdmin)
        {
            await RefreshAdminOperationsAsync();
            await RefreshAdminFinancialsAsync();
        }
        else
        {
            await RefreshCashierAsync();
        }
    }

    private async Task RefreshCashierAsync()
    {
        var uid = _session.CurrentUser?.Id;
        if (uid is null or < 1)
            return;

        var today = DateTime.Today;
        DashboardSubtitle.Text = today.ToString("dddd d MMMM yyyy");

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var (localStart, localEnd) = LocalDayRange(today);
        var summary = await ActivityReportBuilder.BuildAsync(db, localStart, localEnd, uid);
        if (!ViewAsync.StillHere(this))
            return;

        CashierAcomptes.Text = $"{summary.AcomptesEncaissesUsd:N2}";
        CashierReglements.Text = $"{summary.ReglementsDetteEncaissesUsd:N2}";
        CashierEncaisse.Text = $"{summary.TotalEncaisseUsd:N2}";
        CashierInvoiceCount.Text = summary.InvoiceCount == 0
            ? "Aucune facture émise aujourd’hui"
            : $"{summary.InvoiceCount} facture(s) émise(s)";
        CashierAttendu.Text = $"Total attendu (jour) : {summary.VolumeFacturesUsd:N2} $";
        CashierEncours.Text = summary.EncoursDettesUsd > 0m
            ? $"Encours sur mes clôtures : {summary.EncoursDettesUsd:N2} $"
            : "Aucun encours sur mes clôtures";
    }

    private async Task RefreshAdminFinancialsAsync()
    {
        if (AdminPeriodFilter.SelectedValue is not DashboardPeriodKind periodKind)
            return;

        var now = DateTime.Now;
        var (localStart, localEnd) = DashboardPeriodRange(periodKind, now);
        DashboardSubtitle.Text = periodKind switch
        {
            DashboardPeriodKind.MonthToDate => now.ToString("MMMM yyyy"),
            DashboardPeriodKind.YearToDate => now.Year.ToString(),
            DashboardPeriodKind.Last30Days => "30 derniers jours",
            _ => "Historique complet"
        };

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var summary = await ActivityReportBuilder.BuildAsync(db, localStart, localEnd, null);
        if (!ViewAsync.StillHere(this))
            return;

        KpiEncaisse.Text = $"{summary.TotalEncaisseUsd:N2}";
        KpiAttendu.Text = $"{summary.VolumeFacturesUsd:N2}";
        KpiEncours.Text = $"{summary.EncoursDettesUsd:N2}";
        KpiNetClotures.Text = $"{summary.FinalesNetFactureUsd:N2}";
        RentalsCompletedRun.Text = summary.CompletedRentals.ToString();
    }

    private async Task RefreshAdminOperationsAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var now = DateTime.Now;
        ClientsCount.Text = (await db.Clients.CountAsync()).ToString();
        var createdRows = await db.Clients.Select(c => c.CreatedAt).ToListAsync();
        ClientsNewThisMonthRun.Text = createdRows
            .Count(d => IsLocalDateInRange(d, new DateTime(now.Year, now.Month, 1), now.Date.AddDays(1)))
            .ToString();

        var activeVehicleIds = await db.Vehicles
            .Where(v => v.Status == VehicleStatus.Active)
            .Select(v => v.Id)
            .ToListAsync();
        var rentedIds = await db.Rentals
            .Where(r => r.Status == RentalStatus.Active)
            .Select(r => r.VehicleId)
            .Distinct()
            .ToListAsync();
        var rentedSet = rentedIds.ToHashSet();

        VehiclesCount.Text = activeVehicleIds.Count.ToString();
        VehiclesAvailableRun.Text = activeVehicleIds.Count(id => !rentedSet.Contains(id)).ToString();
        VehiclesOnRentalRun.Text = activeVehicleIds.Count(id => rentedSet.Contains(id)).ToString();
        ActiveRentals.Text = (await db.Rentals.CountAsync(r => r.Status == RentalStatus.Active)).ToString();
    }
}
