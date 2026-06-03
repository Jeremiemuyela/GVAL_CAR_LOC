using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc.Views;

public partial class ReportsView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly SessionService _session;
    private readonly bool _isAdmin;
    private readonly GridPaging<CashierReportRow> _cashierGridPaging;
    private bool _filtersReady;
    private bool _isRefreshing;
    private const int AllCashiersId = 0;
    private const int AdminPeriodMonthlyIndex = 0;
    private const int AdminPeriodDailyIndex = 1;

    private sealed class CashierFilterItem
    {
        public int Id { get; init; }
        public string Label { get; init; } = string.Empty;
    }

    public ReportsView(IServiceProvider services)
    {
        _services = services;
        _session = services.GetRequiredService<SessionService>();
        _isAdmin = _session.IsAdmin;
        InitializeComponent();
        _cashierGridPaging = new GridPaging<CashierReportRow>(CashierMonthlyGrid, CashierMonthlyGridPager);
        Loaded += async (_, _) =>
        {
            ApplyRoleUi();
            await InitializeFiltersAsync();
            await RefreshReportAsync();
        };
    }

    private void ApplyRoleUi()
    {
        if (_isAdmin)
            return;

        PageTitle.Text = "Ma caisse";
        AdminFiltersCard.Visibility = Visibility.Collapsed;
        AdminCashierMonthlyPanel.Visibility = Visibility.Collapsed;
        AttenduSection.Visibility = Visibility.Collapsed;
        ClotureSection.Visibility = Visibility.Collapsed;
        ActiviteSection.Visibility = Visibility.Collapsed;
        CashierDailyHintPanel.Visibility = Visibility.Visible;
    }

    private async Task InitializeFiltersAsync()
    {
        if (_filtersReady)
            return;

        if (!_isAdmin)
        {
            _filtersReady = true;
            return;
        }

        if (AdminPeriodModeCombo.Items.Count == 0)
        {
            AdminPeriodModeCombo.Items.Add("Mensuelle (mois et année)");
            AdminPeriodModeCombo.Items.Add("Journalière (une journée par caissier)");
        }

        AdminPeriodModeCombo.SelectedIndex = AdminPeriodMonthlyIndex;
        AdminDailyDatePicker.SelectedDate = DateTime.Today;

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var years = await db.Invoices
            .Select(i => i.IssuedAt.Year)
            .Distinct()
            .OrderByDescending(y => y)
            .ToListAsync();

        if (years.Count == 0)
            years.Add(DateTime.Today.Year);
        if (!years.Contains(DateTime.Today.Year))
            years.Insert(0, DateTime.Today.Year);

        YearFilter.ItemsSource = years;
        YearFilter.SelectedItem = DateTime.Today.Year;

        MonthFilter.ItemsSource = Enumerable.Range(1, 12)
            .Select(m => new KeyValuePair<int, string>(m, new DateTime(2000, m, 1).ToString("MMMM")))
            .ToList();
        MonthFilter.DisplayMemberPath = "Value";
        MonthFilter.SelectedValuePath = "Key";
        MonthFilter.SelectedValue = DateTime.Today.Month;
        
        var cashiers = await db.Users
            .Where(u => u.Role == UserRole.Caissier || u.Role == UserRole.Admin)
            .OrderBy(u => u.DisplayName)
            .ThenBy(u => u.Username)
            .Select(u => new CashierFilterItem
            {
                Id = u.Id,
                Label = string.IsNullOrWhiteSpace(u.DisplayName) ? u.Username : u.DisplayName
            })
            .ToListAsync();
        cashiers.Insert(0, new CashierFilterItem { Id = AllCashiersId, Label = "Tous les caissiers" });
        CashierFilter.ItemsSource = cashiers;
        CashierFilter.DisplayMemberPath = "Label";
        CashierFilter.SelectedValuePath = "Id";
        CashierFilter.SelectedValue = AllCashiersId;

        SyncAdminPeriodFiltersVisibility();
        _filtersReady = true;
    }

    private bool AdminDailyPeriodSelected =>
        _isAdmin && AdminPeriodModeCombo.SelectedIndex == AdminPeriodDailyIndex;

    private void SyncAdminPeriodFiltersVisibility()
    {
        if (!_isAdmin)
            return;

        var daily = AdminDailyPeriodSelected;
        AdminMonthlyFiltersHost.Visibility = daily ? Visibility.Collapsed : Visibility.Visible;
        AdminDailyFiltersHost.Visibility = daily ? Visibility.Visible : Visibility.Collapsed;
        AdminCashierMonthlyPanel.Visibility = daily ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void AdminPeriodModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_filtersReady)
            return;

        SyncAdminPeriodFiltersVisibility();
        await RefreshReportAsync();
    }

    private async void AdminDailyDatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_filtersReady || !AdminDailyPeriodSelected)
            return;

        await RefreshReportAsync();
    }

    private async Task RefreshReportAsync()
    {
        if (!_filtersReady || _isRefreshing)
            return;

        DateTime start;
        DateTime end;
        int? restrictToIssuerId;

        if (_isAdmin)
        {
            var selectedCashierId = CashierFilter.SelectedValue as int? ?? AllCashiersId;
            restrictToIssuerId = selectedCashierId == AllCashiersId ? null : selectedCashierId;

            if (AdminDailyPeriodSelected)
            {
                var day = AdminDailyDatePicker.SelectedDate?.Date ?? DateTime.Today;
                start = day;
                end = day.AddDays(1);
            }
            else
            {
                if (MonthFilter.SelectedValue is not int month || YearFilter.SelectedItem is not int year)
                    return;
                start = new DateTime(year, month, 1);
                end = start.AddMonths(1);
            }

            var cashierLabel = (CashierFilter.SelectedItem as CashierFilterItem)?.Label ?? "Caissiers";
            AdminPeriodCaption.Visibility = Visibility.Visible;
            AdminPeriodCaption.Text = AdminDailyPeriodSelected
                ? $"{start:dd/MM/yyyy} · {(restrictToIssuerId == null ? "Tous" : cashierLabel)}"
                : $"{start:MMMM yyyy} · {(restrictToIssuerId == null ? "Tous" : cashierLabel)}";
        }
        else
        {
            var uid = _session.CurrentUser?.Id;
            if (uid is null or < 1)
                return;
            start = DateTime.Today;
            end = start.AddDays(1);
            restrictToIssuerId = uid;
            CashierDailyHintText.Text = $"Journée du {DateTime.Today:dd/MM/yyyy}.";
        }

        _isRefreshing = true;
        try
        {
            var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
            await using var db = await factory.CreateDbContextAsync();

            var summary = await ActivityReportBuilder.BuildAsync(db, start, end, restrictToIssuerId);
            if (!ViewAsync.StillHere(this))
                return;

            InvoiceCountText.Text = summary.InvoiceCount == 0
                ? " · aucune facture"
                : $" · {summary.InvoiceCount} facture(s)";
            AcomptesEncaisses.Text = $"{summary.AcomptesEncaissesUsd:N2}";
            ReglementsDetteEncaisses.Text = $"{summary.ReglementsDetteEncaissesUsd:N2}";
            TotalEncaisse.Text = $"{summary.TotalEncaisseUsd:N2}";
            TotalToutType.Text = $"{summary.VolumeFacturesUsd:N2}";
            NouvellesDettesInitial.Text = $"{summary.NouvellesDettesInitialUsd:N2}";
            EncoursDettes.Text = $"{summary.EncoursDettesUsd:N2}";
            FinalesNetFacture.Text = $"{summary.FinalesNetFactureUsd:N2}";
            FinalesNetPartBase.Text = $"{summary.FinalesNetPartBaseUsd:N2}";
            FinalesNetPartPenalite.Text = $"{summary.FinalesNetPartPenaliteUsd:N2}";
            CreanceBaseFormule.Text = $"{summary.CreanceBaseUsd:N2}";
            CreancePenaliteFormule.Text = $"{summary.CreancePenaliteUsd:N2}";
            CompletedRentals.Text = summary.CompletedRentals.ToString();
            FinalesRetardCount.Text = summary.FinalesAvecRetardCount.ToString();

            if (_isAdmin && !AdminDailyPeriodSelected)
            {
                var selectedCashierId = CashierFilter.SelectedValue as int? ?? AllCashiersId;
                var onlyOne = selectedCashierId == AllCashiersId ? null : (int?)selectedCashierId;
                var monthlyByCashier =
                    await ActivityReportBuilder.BuildCashierRowsAsync(db, start, end, onlyOne);
                if (!ViewAsync.StillHere(this))
                    return;

                _cashierGridPaging.SetItems(monthlyByCashier);
                CashierEmptyState.Visibility = monthlyByCashier.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                CashierEmptyState.Text = "Aucune facture pour ce mois/année.";
            }
            else if (_isAdmin && AdminDailyPeriodSelected)
            {
                _cashierGridPaging.SetItems(Array.Empty<CashierReportRow>());
                CashierEmptyState.Visibility = Visibility.Visible;
                CashierEmptyState.Text = "Tableau par caissier : mode mensuel uniquement.";
            }
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private async void Filter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_filtersReady)
            return;

        await RefreshReportAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshReportAsync();
    }

    private async void PrintReport_Click(object sender, RoutedEventArgs e)
    {
        DateTime start;
        DateTime end;
        int? restrictToIssuerId;
        string printJobSuffix;
        string? reportSubtitle;
        string? excelPeriodSubtitle;

        if (_isAdmin)
        {
            var selectedCashierId = CashierFilter.SelectedValue as int? ?? AllCashiersId;
            var selectedCashierName = (CashierFilter.SelectedItem as CashierFilterItem)?.Label ?? "Tous les caissiers";
            restrictToIssuerId = selectedCashierId == AllCashiersId ? null : selectedCashierId;

            if (AdminDailyPeriodSelected)
            {
                var day = AdminDailyDatePicker.SelectedDate?.Date;
                if (day == null)
                {
                    MessageBox.Show("Choisissez une date pour le rapport journalier.", "GVAL CarLoc",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                start = day.Value;
                end = start.AddDays(1);
                printJobSuffix = $"{start:dd-MM-yyyy} — {selectedCashierName}";
                var line = $"Journée du {start:dd/MM/yyyy} — {selectedCashierName}";
                reportSubtitle = line;
                excelPeriodSubtitle = line;
            }
            else
            {
                if (MonthFilter.SelectedValue is not int month || YearFilter.SelectedItem is not int year)
                {
                    MessageBox.Show("Sélectionnez un mois et une année.", "GVAL CarLoc",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                start = new DateTime(year, month, 1);
                end = start.AddMonths(1);
                printJobSuffix = $"{month:D2}/{year} — {selectedCashierName}";
                reportSubtitle = null;
                excelPeriodSubtitle = null;
            }
        }
        else
        {
            var uid = _session.CurrentUser?.Id;
            if (uid is null or < 1)
            {
                MessageBox.Show("Session invalide.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            start = DateTime.Today;
            end = start.AddDays(1);
            restrictToIssuerId = uid;
            var me = string.IsNullOrWhiteSpace(_session.CurrentUser!.DisplayName)
                ? _session.CurrentUser.Username
                : _session.CurrentUser.DisplayName;
            printJobSuffix = $"{DateTime.Today:dd-MM-yyyy} — {me}";
            var dayLine = $"Journée du {DateTime.Today:dd/MM/yyyy} — votre activité";
            reportSubtitle = dayLine;
            excelPeriodSubtitle = dayLine;
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        var company = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1);
        if (company == null)
        {
            MessageBox.Show("Profil société introuvable. Complétez l’administration (en-tête).", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var summary = await ActivityReportBuilder.BuildAsync(db, start, end, restrictToIssuerId);

        var doc = PrintLayoutService.BuildReportDocument(company, summary, reportSubtitle, cashierScopeOnly: !_isAdmin);
        PrintLayoutService.PrintDocument(doc, _isAdmin
                ? $"Rapport d’activité GVAL — {printJobSuffix}"
                : $"Ma caisse — {printJobSuffix}",
            path => PrintableExcelExportService.ExportActivityReportAsync(path, company, summary, excelPeriodSubtitle,
                cashierScopeOnly: !_isAdmin));
    }
}
