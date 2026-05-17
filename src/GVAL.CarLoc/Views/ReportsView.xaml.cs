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
    private bool _filtersReady;
    private bool _isRefreshing;
    private const int AllCashiersId = 0;
    private const int AdminPeriodMonthlyIndex = 0;
    private const int AdminPeriodDailyIndex = 1;

    private sealed class CashierMonthlyRow
    {
        public string CashierName { get; init; } = string.Empty;
        public int InvoiceCount { get; init; }
        /// <summary>Somme des montants de toutes les factures du caissier sur la période.</summary>
        public decimal VolumeFacturesUsd { get; init; }
        public decimal EncaissementsUsd { get; init; }
        public decimal AcomptesUsd { get; init; }
        public decimal FinalesUsd { get; init; }
        public decimal ReglementsDetteUsd { get; init; }
        public decimal FinalesNetPartBaseUsd { get; init; }
        public decimal FinalesNetPartPenaliteUsd { get; init; }
        public decimal NouvellesDettesUsd { get; init; }
        public decimal EncoursDettesUsd { get; init; }
    }
    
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
        {
            ReportGuideAdminNote.Visibility = Visibility.Visible;
            return;
        }

        ReportGuideAdminNote.Visibility = Visibility.Collapsed;
        ReportsIntroText.Text =
            "Votre journée : les cartes du bas reprennent la même logique que le rapport admin — encaissements (acomptes + règlements dette) séparés des montants facturés à la clôture (finales). L’encours dettes est le total actuel des soldes ouverts.";
        AdminFiltersCard.Visibility = Visibility.Collapsed;
        AdminCashierMonthlyPanel.Visibility = Visibility.Collapsed;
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

    private static async Task<ActivityReportSummary> BuildActivityReportSummaryAsync(AppDbContext db, DateTime start,
        DateTime end, int? restrictToIssuerId)
    {
        var invoicesQuery = db.Invoices.Where(i => i.IssuedAt >= start && i.IssuedAt < end);
        if (restrictToIssuerId.HasValue)
            invoicesQuery = invoicesQuery.Where(i => i.IssuedByUserId == restrictToIssuerId.Value);

        var invoiceRows = await invoicesQuery
            .Select(i => new { i.Kind, i.TotalAmountUsd, i.PenaltyAmountUsd, i.BaseAmountUsd, i.ExtraDays })
            .ToListAsync();

        var acomptes = invoiceRows.Where(i => i.Kind == InvoiceKind.Acompte).Sum(i => i.TotalAmountUsd);
        var finalesRows = invoiceRows.Where(i => i.Kind == InvoiceKind.Finale).ToList();
        var finalesSum = finalesRows.Sum(i => i.TotalAmountUsd);
        var regl = invoiceRows.Where(i => i.Kind == InvoiceKind.ReglementDette).Sum(i => i.TotalAmountUsd);
        var penalitesFinales = finalesRows.Sum(i => i.PenaltyAmountUsd);
        decimal finalesNetPartBase = 0m, finalesNetPartPenalite = 0m;
        foreach (var row in finalesRows)
        {
            RentalBilling.SplitFinalNetIntoBaseAndPenalty(row.BaseAmountUsd, row.PenaltyAmountUsd, row.TotalAmountUsd,
                out var nb, out var np);
            finalesNetPartBase += nb;
            finalesNetPartPenalite += np;
        }
        var retardCount = finalesRows.Count(i => i.ExtraDays > 0);
        var sommeBases = finalesRows.Sum(i => i.BaseAmountUsd);
        var volumeFactures = invoiceRows.Sum(i => i.TotalAmountUsd);
        var (reglSurBase, reglSurPenalite) =
            ActivityReportAllocation.SumReglementSplitInPeriod(db, start, end, restrictToIssuerId);

        var completedQuery = db.Rentals.Where(r =>
            r.Status == RentalStatus.Completed &&
            r.ActualEndDate.HasValue &&
            r.ActualEndDate.Value >= start &&
            r.ActualEndDate.Value < end);
        if (restrictToIssuerId.HasValue)
        {
            var issuer = restrictToIssuerId.Value;
            completedQuery = completedQuery.Where(r => db.Invoices.Any(i =>
                i.RentalId == r.Id &&
                i.IssuedAt >= start &&
                i.IssuedAt < end &&
                i.IssuedByUserId == issuer));
        }

        var completed = await completedQuery.CountAsync();

        return new ActivityReportSummary
        {
            InvoiceCount = invoiceRows.Count,
            AcomptesEncaissesUsd = acomptes,
            ReglementsDetteEncaissesUsd = regl,
            TotalEncaisseUsd = acomptes + regl,
            FinalesNetFactureUsd = finalesSum,
            FinalesNetPartBaseUsd = finalesNetPartBase,
            FinalesNetPartPenaliteUsd = finalesNetPartPenalite,
            VolumeFacturesUsd = volumeFactures,
            SommeBasesContractuellesUsd = sommeBases,
            CreanceBaseFormuleUsd = sommeBases - acomptes,
            ReglementsDetteSurBaseUsd = reglSurBase,
            ReglementsDetteSurPenaliteUsd = reglSurPenalite,
            CreancePenaliteFormuleUsd = penalitesFinales - reglSurPenalite,
            CompletedRentals = completed,
            FinalesAvecRetardCount = retardCount,
            PenalitesSurFinalesUsd = penalitesFinales
        };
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
                ? $"Affichage : journée du {start:dd/MM/yyyy} — {(restrictToIssuerId == null ? "tous les caissiers (cumul)" : cashierLabel)}."
                : $"Affichage : {start:MMMM yyyy} — {(restrictToIssuerId == null ? "tous les caissiers (cumul)" : cashierLabel)}.";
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

            var summary = await BuildActivityReportSummaryAsync(db, start, end, restrictToIssuerId);
            if (!ViewAsync.StillHere(this))
                return;

            InvoiceCount.Text = summary.InvoiceCount.ToString();
            AcomptesEncaisses.Text = $"{summary.AcomptesEncaissesUsd:N2} $";
            ReglementsDetteEncaisses.Text = $"{summary.ReglementsDetteEncaissesUsd:N2} $";
            TotalEncaisse.Text = $"{summary.TotalEncaisseUsd:N2} $";
            FinalesNetFacture.Text = $"{summary.FinalesNetFactureUsd:N2} $";
            FinalesNetPartBase.Text = $"{summary.FinalesNetPartBaseUsd:N2} $";
            FinalesNetPartPenalite.Text = $"{summary.FinalesNetPartPenaliteUsd:N2} $";
            PenalitesFinalesBrut.Text =
                $"Pénalité brute sur les finales (montant retard avant solde par acomptes) : {summary.PenalitesSurFinalesUsd:N2} $ — la carte « dont pénalité dans le net » montre ce qui reste réellement dû au titre du retard après les acomptes.";
            VolumeFacturesTotal.Text = $"{summary.VolumeFacturesUsd:N2} $";
            SommeBasesContractuelles.Text = $"{summary.SommeBasesContractuellesUsd:N2} $";
            SommePenalites.Text = $"{summary.PenalitesSurFinalesUsd:N2} $";
            CreanceBaseFormule.Text = $"{summary.CreanceBaseFormuleUsd:N2} $";
            CreancePenaliteFormule.Text = $"{summary.CreancePenaliteFormuleUsd:N2} $";
            ReglementsDetteSurBase.Text = $"{summary.ReglementsDetteSurBaseUsd:N2} $";
            ReglementsDetteSurPenalite.Text = $"{summary.ReglementsDetteSurPenaliteUsd:N2} $";
            VentilationDettesDetail.Text =
                $"Bases contractuelles sur finales : {summary.SommeBasesContractuellesUsd:N2} $ − acomptes encaissés : {summary.AcomptesEncaissesUsd:N2} $ = créance base (formule). " +
                $"Pénalités brutes sur finales : {summary.PenalitesSurFinalesUsd:N2} $ − règl. dette sur pénalités : {summary.ReglementsDetteSurPenaliteUsd:N2} $ = créance pénalité (formule). " +
                $"Règlements dette totaux : {summary.ReglementsDetteEncaissesUsd:N2} $ (dont {summary.ReglementsDetteSurBaseUsd:N2} $ sur base, {summary.ReglementsDetteSurPenaliteUsd:N2} $ sur pénalité — imputation base d’abord).";
            CompletedRentals.Text = $"{summary.CompletedRentals} location(s) terminée(s).";
            LateStats.Text =
                $"{summary.FinalesAvecRetardCount} facture(s) finale(s) avec retard (jours supplémentaires). Pénalité brute : {summary.PenalitesSurFinalesUsd:N2} $ ; part de pénalité dans le net facturé : {summary.FinalesNetPartPenaliteUsd:N2} $ (acomptes imputés à la base en premier).";

            if (_isAdmin && !AdminDailyPeriodSelected)
            {
                var cashierRows = await db.Invoices
                    .Where(i => i.IssuedAt >= start && i.IssuedAt < end)
                    .Join(db.Users,
                        i => i.IssuedByUserId,
                        u => u.Id,
                        (i, u) => new
                        {
                            UserId = u.Id,
                            CashierName = string.IsNullOrWhiteSpace(u.DisplayName) ? u.Username : u.DisplayName,
                            u.Role,
                            i.Kind,
                            i.TotalAmountUsd,
                            i.BaseAmountUsd,
                            i.PenaltyAmountUsd
                        })
                    .Where(x => x.Role == UserRole.Caissier || x.Role == UserRole.Admin)
                    .ToListAsync();
                if (!ViewAsync.StillHere(this))
                    return;

                var newDebtList = await db.Debts
                    .Where(d => d.OpenedAt >= start && d.OpenedAt < end)
                    .Join(db.Invoices, d => d.FinalInvoiceId, inv => inv.Id,
                        (d, inv) => new { inv.IssuedByUserId, d.InitialAmountUsd })
                    .ToListAsync();
                var newDebtByUser = newDebtList
                    .GroupBy(x => x.IssuedByUserId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.InitialAmountUsd));

                var openDebtList = await db.Debts
                    .Where(d => d.BalanceUsd > 0m)
                    .Join(db.Invoices, d => d.FinalInvoiceId, inv => inv.Id,
                        (d, inv) => new { inv.IssuedByUserId, d.BalanceUsd })
                    .ToListAsync();
                var openDebtByUser = openDebtList
                    .GroupBy(x => x.IssuedByUserId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.BalanceUsd));

                var selectedCashierId = CashierFilter.SelectedValue as int? ?? AllCashiersId;
                var filteredCashierRows = selectedCashierId == AllCashiersId
                    ? cashierRows
                    : cashierRows.Where(x => x.UserId == selectedCashierId).ToList();

                var monthlyByCashier = filteredCashierRows
                    .GroupBy(x => new { x.UserId, x.CashierName })
                    .Select(g =>
                    {
                        var acomptesUsd = g.Where(x => x.Kind == InvoiceKind.Acompte).Sum(x => x.TotalAmountUsd);
                        var reglUsd = g.Where(x => x.Kind == InvoiceKind.ReglementDette).Sum(x => x.TotalAmountUsd);
                        decimal partBase = 0m, partPen = 0m;
                        foreach (var x in g.Where(x => x.Kind == InvoiceKind.Finale))
                        {
                            RentalBilling.SplitFinalNetIntoBaseAndPenalty(x.BaseAmountUsd, x.PenaltyAmountUsd,
                                x.TotalAmountUsd, out var nb, out var np);
                            partBase += nb;
                            partPen += np;
                        }

                        return new CashierMonthlyRow
                        {
                            CashierName = g.Key.CashierName,
                            InvoiceCount = g.Count(),
                            VolumeFacturesUsd = g.Sum(x => x.TotalAmountUsd),
                            EncaissementsUsd = acomptesUsd + reglUsd,
                            AcomptesUsd = acomptesUsd,
                            FinalesUsd = g.Where(x => x.Kind == InvoiceKind.Finale).Sum(x => x.TotalAmountUsd),
                            ReglementsDetteUsd = reglUsd,
                            FinalesNetPartBaseUsd = partBase,
                            FinalesNetPartPenaliteUsd = partPen,
                            NouvellesDettesUsd = newDebtByUser.GetValueOrDefault(g.Key.UserId, 0m),
                            EncoursDettesUsd = openDebtByUser.GetValueOrDefault(g.Key.UserId, 0m)
                        };
                    })
                    .OrderByDescending(x => x.VolumeFacturesUsd)
                    .ThenBy(x => x.CashierName)
                    .ToList();

                CashierMonthlyGrid.ItemsSource = monthlyByCashier;
                CashierEmptyState.Visibility = monthlyByCashier.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                CashierEmptyState.Text = "Aucune facture pour ce mois/année.";
            }
            else if (_isAdmin && AdminDailyPeriodSelected)
            {
                CashierMonthlyGrid.ItemsSource = null;
                CashierEmptyState.Visibility = Visibility.Visible;
                CashierEmptyState.Text =
                    "Vue journalière : le détail par caissier pour le mois est disponible en mode « Mensuelle ». Ici, les cartes du haut correspondent à la journée et au filtre caissier choisis.";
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

        var summary = await BuildActivityReportSummaryAsync(db, start, end, restrictToIssuerId);

        var doc = PrintLayoutService.BuildReportDocument(company, summary, reportSubtitle);
        PrintLayoutService.PrintDocument(doc, $"Rapport d’activité GVAL — {printJobSuffix}",
            path => PrintableExcelExportService.ExportActivityReportAsync(path, company, summary, excelPeriodSubtitle));
    }
}
