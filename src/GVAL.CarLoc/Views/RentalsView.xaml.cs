using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc.Views;

public partial class RentalsView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly GridPaging<Rental> _activeGridPaging;
    private Rental? _selectedActive;
    private int? _editingRentalId;
    private int? _originalVehicleId;

    public RentalsView(IServiceProvider services)
    {
        _services = services;
        InitializeComponent();
        _activeGridPaging = new GridPaging<Rental>(ActiveGrid, ActiveGridPager);
        Loaded += async (_, _) =>
        {
            var session = _services.GetRequiredService<SessionService>();
            DailyRateBox.IsReadOnly = !session.IsAdmin;
            DailyRateHelpText.Text = session.IsAdmin
                ? "Admin : vous pouvez ajuster ce tarif pour valider une remise."
                : "Caissier : tarif standard appliqué automatiquement.";
            EditRentalButton.Visibility = session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
            AdminQuickRatePanel.Visibility = session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;

            StartDatePicker.SelectedDate = DateTime.Today;
            EndDatePicker.SelectedDate = DateTime.Today.AddDays(2);
            NewRentalPanel.Visibility = Visibility.Collapsed;
            await RefreshAsync();
        };
    }

    private async void OpenNewRental_Click(object sender, RoutedEventArgs e)
    {
        _editingRentalId = null;
        _originalVehicleId = null;
        RentalFormTitle.Text = "Enregistrer une location";
        SaveRentalButton.Content = "Enregistrer la location";
        NewRentalPanel.Visibility = Visibility.Visible;
        StartDatePicker.SelectedDate = DateTime.Today;
        EndDatePicker.SelectedDate = DateTime.Today.AddDays(2);

        await RefreshAsync();
        if (!ViewAsync.StillHere(this))
            return;

        ApplyDefaultRentalFormSelections();
        if (GetAvailableVehicleCount() == 0)
        {
            MessageBox.Show(
                "Aucun véhicule disponible pour une nouvelle location.\n\n" +
                "Tous les véhicules actifs sont déjà loués, ou aucun véhicule n’est actif. " +
                "Clôturez une location en cours ou réactivez un véhicule dans « Véhicules ».",
                "GVAL CarLoc",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void CancelNewRental_Click(object sender, RoutedEventArgs e)
    {
        _editingRentalId = null;
        _originalVehicleId = null;
        RentalFormTitle.Text = "Enregistrer une location";
        SaveRentalButton.Content = "Enregistrer la location";
        NewRentalPanel.Visibility = Visibility.Collapsed;
        ClientsBox.SelectedItem = null;
        VehiclesBox.SelectedItem = null;
        DailyRateBox.Clear();
    }

    private void VehiclesBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (VehiclesBox.SelectedItem is not Vehicle v || v.Category == null)
            return;

        /* En modification de location, ne pas écraser un tarif négocié si le véhicule n’a pas changé. */
        if (_editingRentalId != null &&
            _originalVehicleId.HasValue &&
            v.Id == _originalVehicleId.Value)
            return;

        DailyRateBox.Text = v.Category.DailyRateUsd.ToString("N2");
    }

    private async Task RefreshAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        ClientsBox.ItemsSource = await db.Clients.OrderBy(c => c.FullName).ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var rentedIds = await db.Rentals
            .Where(r => r.Status == RentalStatus.Active)
            .Select(r => r.VehicleId)
            .ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var vehicles = await db.Vehicles
            .Include(v => v.Category)
            .Where(v => v.Status == VehicleStatus.Active && !rentedIds.Contains(v.Id))
            .OrderBy(v => v.LicensePlate)
            .ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        VehiclesBox.ItemsSource = vehicles;
        VehiclesBox.SelectedItem = null;

        var active = await db.Rentals
            .Include(r => r.Client)
            .Include(r => r.Vehicle)
            .ThenInclude(v => v.Category)
            .Where(r => r.Status == RentalStatus.Active)
            .OrderByDescending(r => r.StartDate)
            .ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        _activeGridPaging.SetItems(active);
    }

    private void ActiveGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedActive = ActiveGrid.SelectedItem as Rental;
        EditRentalButton.IsEnabled = _services.GetRequiredService<SessionService>().IsAdmin && _selectedActive != null;
        if (_selectedActive != null)
        {
            ActualReturnDatePicker.SelectedDate = _selectedActive.ActualEndDate?.Date ?? DateTime.Today;

            var (plannedDays, _, baseAmt, _, _) = RentalBilling.Compute(
                _selectedActive.StartDate,
                _selectedActive.PlannedEndDate,
                _selectedActive.PlannedEndDate,
                _selectedActive.DailyRateUsd);
            var suggestedHalf = Math.Round(baseAmt / 2m, 2);
            BillingAmountBox.Text = suggestedHalf.ToString("N2");
            if (_services.GetRequiredService<SessionService>().IsAdmin)
                AdminQuickDailyRateBox.Text = _selectedActive.DailyRateUsd.ToString("N2");
        }
        else
        {
            ActualReturnDatePicker.SelectedDate = null;
            AdminQuickDailyRateBox.Clear();
        }
    }

    private async void SaveActualReturn_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActive == null)
        {
            MessageBox.Show("Sélectionnez une location active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var d = ActualReturnDatePicker.SelectedDate?.Date;
        if (d == null)
        {
            MessageBox.Show("Choisissez la date de retour effectif.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        await FinalizeActiveRentalAtDateAsync(d.Value);
    }

    private async void ClearActualReturn_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActive == null)
        {
            MessageBox.Show("Sélectionnez une location active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show(
                "Réinitialiser la date affichée ? Si une date de retour était encore enregistrée pour cette location active (données anciennes), elle sera effacée de la base.",
                "GVAL CarLoc", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
            return;

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var rental = await db.Rentals.FirstOrDefaultAsync(r => r.Id == _selectedActive.Id);
        if (rental == null || rental.Status != RentalStatus.Active)
        {
            MessageBox.Show("Cette location n’est plus active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            await RefreshAsync();
            return;
        }

        rental.ActualEndDate = null;
        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        await RefreshAsync();
        if (!ViewAsync.StillHere(this))
            return;

        _activeGridPaging.TrySelect(r => r.Id == rental.Id);
    }

    private async void AdminQuickSaveDailyRate_Click(object sender, RoutedEventArgs e)
    {
        var session = _services.GetRequiredService<SessionService>();
        if (!session.IsAdmin)
            return;

        if (_selectedActive == null)
        {
            MessageBox.Show("Sélectionnez une location active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var raw = (AdminQuickDailyRateBox.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(raw, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var rate) || rate < 0)
        {
            MessageBox.Show("Indiquez un tarif journalier USD valide (≥ 0).", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        var rental = await db.Rentals.FirstOrDefaultAsync(r => r.Id == _selectedActive.Id);
        if (rental == null || rental.Status != RentalStatus.Active)
        {
            MessageBox.Show("Cette location n’est plus active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            await RefreshAsync();
            return;
        }

        rental.DailyRateUsd = rate;
        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        await RefreshAsync();
        if (!ViewAsync.StillHere(this))
            return;

        _activeGridPaging.TrySelect(r => r.Id == rental.Id);

        MessageBox.Show("Tarif journalier mis à jour.", "GVAL CarLoc", MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private async void EditRental_Click(object sender, RoutedEventArgs e)
    {
        var session = _services.GetRequiredService<SessionService>();
        if (!session.IsAdmin)
            return;

        if (_selectedActive == null)
        {
            MessageBox.Show("Sélectionnez une location active à modifier.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        var rental = await db.Rentals
            .Include(r => r.Vehicle)
            .ThenInclude(v => v.Category)
            .FirstOrDefaultAsync(r => r.Id == _selectedActive.Id);
        if (rental == null || rental.Status != RentalStatus.Active)
        {
            MessageBox.Show("Cette location n’est plus active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            await RefreshAsync();
            return;
        }

        var rentedIds = await db.Rentals
            .Where(r => r.Status == RentalStatus.Active && r.Id != rental.Id)
            .Select(r => r.VehicleId)
            .ToListAsync();
        var vehicles = await db.Vehicles
            .Include(v => v.Category)
            .Where(v => v.Id == rental.VehicleId || (v.Status == VehicleStatus.Active && !rentedIds.Contains(v.Id)))
            .OrderBy(v => v.LicensePlate)
            .ToListAsync();

        VehiclesBox.ItemsSource = vehicles;
        ClientsBox.SelectedValuePath = "Id";
        VehiclesBox.SelectedValuePath = "Id";
        ClientsBox.SelectedValue = rental.ClientId;
        VehiclesBox.SelectedValue = rental.VehicleId;
        StartDatePicker.SelectedDate = rental.StartDate.Date;
        EndDatePicker.SelectedDate = rental.PlannedEndDate.Date;
        DailyRateBox.Text = rental.DailyRateUsd.ToString("N2");

        _editingRentalId = rental.Id;
        _originalVehicleId = rental.VehicleId;
        RentalFormTitle.Text = "Modifier la location";
        SaveRentalButton.Content = "Enregistrer les modifications";
        NewRentalPanel.Visibility = Visibility.Visible;
    }

    private async void CreateRental_Click(object sender, RoutedEventArgs e)
    {
        if (ClientsBox.SelectedItem is not Client client)
        {
            MessageBox.Show("Choisissez un client.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (VehiclesBox.SelectedItem is not Vehicle vehicle)
        {
            if (GetAvailableVehicleCount() == 0)
            {
                MessageBox.Show(
                    "Aucun véhicule disponible. Tous les véhicules actifs sont déjà en location, " +
                    "ou la liste n’a pas été rafraîchie — rouvrez « Nouvelle location ».",
                    "GVAL CarLoc",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            else
            {
                MessageBox.Show(
                    "Choisissez un véhicule dans la liste « Véhicule disponible » (clic sur la flèche du menu).",
                    "GVAL CarLoc",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            return;
        }

        var start = StartDatePicker.SelectedDate?.Date;
        var end = EndDatePicker.SelectedDate?.Date;
        if (start == null || end == null)
        {
            MessageBox.Show("Indiquez les dates.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (end < start)
        {
            MessageBox.Show("La fin prévue doit être après le début.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var session = _services.GetRequiredService<SessionService>();
        if (session.CurrentUser == null) return;

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        var v = await db.Vehicles.Include(x => x.Category).FirstAsync(x => x.Id == vehicle.Id);
        var hasOtherActiveRentalOnVehicle = await db.Rentals.AnyAsync(r =>
            r.VehicleId == v.Id &&
            r.Status == RentalStatus.Active &&
            (_editingRentalId == null || r.Id != _editingRentalId.Value));
        if (hasOtherActiveRentalOnVehicle)
        {
            MessageBox.Show("Ce véhicule est déjà en location active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            await RefreshAsync();
            return;
        }

        var sessionRate = _services.GetRequiredService<SessionService>();
        var rate = v.Category.DailyRateUsd;
        if (sessionRate.IsAdmin)
        {
            var raw = (DailyRateBox.Text ?? string.Empty).Trim().Replace(',', '.');
            if (!decimal.TryParse(raw, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out rate) || rate < 0)
            {
                MessageBox.Show("Tarif invalide. Indiquez un montant USD valide (>= 0).", "GVAL CarLoc",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        if (_editingRentalId == null)
        {
            db.Rentals.Add(new Rental
            {
                ClientId = client.Id,
                VehicleId = v.Id,
                StartDate = start.Value,
                PlannedEndDate = end.Value,
                DailyRateUsd = rate,
                Status = RentalStatus.Active,
                CreatedByUserId = session.CurrentUser.Id
            });
        }
        else
        {
            if (!session.IsAdmin)
            {
                MessageBox.Show("Seul un administrateur peut modifier une location.", "GVAL CarLoc",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var existing = await db.Rentals.FirstOrDefaultAsync(r => r.Id == _editingRentalId.Value);
            if (existing == null || existing.Status != RentalStatus.Active)
            {
                MessageBox.Show("Cette location n’est plus active.", "GVAL CarLoc", MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                await RefreshAsync();
                return;
            }

            existing.ClientId = client.Id;
            existing.VehicleId = v.Id;
            existing.StartDate = start.Value;
            existing.PlannedEndDate = end.Value;
            existing.DailyRateUsd = rate;

            if (_originalVehicleId.HasValue && _originalVehicleId.Value != v.Id)
            {
                // Rien à faire sur le statut technique du véhicule :
                // la disponibilité location est pilotée par Rental.Status.
            }
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Enregistrement impossible.\n\n" +
                (ex.InnerException?.Message ?? ex.Message) +
                "\n\nVérifiez que le véhicule n’est pas déjà loué par un collègue (actualisez la page).",
                "GVAL CarLoc",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            await RefreshAsync();
            return;
        }

        if (!ViewAsync.StillHere(this))
            return;

        await RefreshAsync();
        if (!ViewAsync.StillHere(this))
            return;

        NewRentalPanel.Visibility = Visibility.Collapsed;
        ClientsBox.SelectedItem = null;
        VehiclesBox.SelectedItem = null;
        DailyRateBox.Clear();
        var edited = _editingRentalId != null;
        _editingRentalId = null;
        _originalVehicleId = null;
        RentalFormTitle.Text = "Enregistrer une location";
        SaveRentalButton.Content = "Enregistrer la location";
        MessageBox.Show(edited ? "Location modifiée." : "Location enregistrée.", "GVAL CarLoc", MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private int GetAvailableVehicleCount() =>
        VehiclesBox.ItemsSource is System.Collections.IEnumerable vehicles
            ? vehicles.Cast<object>().Count()
            : 0;

    private void ApplyDefaultRentalFormSelections()
    {
        if (ClientsBox.ItemsSource is System.Collections.IEnumerable clients)
        {
            var clientList = clients.Cast<Client>().ToList();
            if (clientList.Count == 1)
                ClientsBox.SelectedItem = clientList[0];
        }

        if (VehiclesBox.ItemsSource is System.Collections.IEnumerable vehicles)
        {
            var vehicleList = vehicles.Cast<Vehicle>().ToList();
            if (vehicleList.Count == 1)
                VehiclesBox.SelectedItem = vehicleList[0];
        }
    }

    private async Task FinalizeActiveRentalAtDateAsync(DateTime actualDate)
    {
        if (_selectedActive == null)
        {
            MessageBox.Show("Sélectionnez une location active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        var rental = await db.Rentals
            .Include(r => r.Vehicle)
            .ThenInclude(v => v.Category)
            .FirstOrDefaultAsync(r => r.Id == _selectedActive.Id);

        if (rental == null || rental.Status != RentalStatus.Active)
        {
            MessageBox.Show("Cette location n’est plus active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            await RefreshAsync();
            return;
        }

        if (actualDate.Date < rental.StartDate.Date)
        {
            MessageBox.Show("Le retour ne peut pas être avant le début de la location.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var (plannedDays, extraDays, baseAmt, penalty, total) = RentalBilling.Compute(
            rental.StartDate,
            rental.PlannedEndDate,
            actualDate,
            rental.DailyRateUsd);
        var alreadyBilled = await db.Invoices
            .Where(i => i.RentalId == rental.Id && i.Kind == InvoiceKind.Acompte)
            .SumAsync(i => i.TotalAmountUsd);
        var finalDue = Math.Max(0m, total - alreadyBilled);

        var debtNote = finalDue > 0m
            ? $"\n\n• Solde sur la facture finale : {finalDue:N2} $ — une dette ouverte sera visible dans « Dettes » jusqu’au règlement complet."
            : "\n\n• Solde nul sur la facture finale : aucune dette ne sera créée.";

        var msg =
            "Clôture immédiate : le véhicule redevient disponible pour une nouvelle location.\n\n" +
            $"Jours prévus : {plannedDays} × {rental.DailyRateUsd}$ = {baseAmt:N2} $\n" +
            $"Jours de dépassement : {extraDays} → pénalité : {penalty:N2} $\n" +
            $"Total global : {total:N2} $\n" +
            $"Acomptes encaissés : {alreadyBilled:N2} $\n" +
            $"Net sur la facture finale : {finalDue:N2} $" +
            debtNote +
            "\n\nConfirmer la clôture ?";

        if (MessageBox.Show(msg, "GVAL CarLoc — Clôture", MessageBoxButton.OKCancel, MessageBoxImage.Question) !=
            MessageBoxResult.OK)
            return;

        var session = _services.GetRequiredService<SessionService>();
        if (session.CurrentUser == null)
            return;

        rental.ActualEndDate = actualDate;
        rental.Status = RentalStatus.Completed;

        var invoice = new Invoice
        {
            RentalId = rental.Id,
            Kind = InvoiceKind.Finale,
            IssuedAt = DateTime.UtcNow,
            PlannedDays = plannedDays,
            ExtraDays = extraDays,
            BaseAmountUsd = baseAmt,
            PenaltyAmountUsd = penalty,
            TotalAmountUsd = finalDue,
            Notes = $"Facture finale établie à la clôture du {actualDate:dd/MM/yyyy}. " +
                    $"Base contractuelle: {plannedDays} jour(s) × {rental.DailyRateUsd:N2} $ = {baseAmt:N2} $. " +
                    $"Pénalité de retard: {extraDays} jour(s) × {rental.DailyRateUsd:N2} $ = {penalty:N2} $. " +
                    $"Total global (base + pénalité): {total:N2} $. " +
                    $"Acomptes encaissés avant cette facture: {alreadyBilled:N2} $. " +
                    $"Net facturé sur cette facture finale: {finalDue:N2} $.",
            IssuedByUserId = session.CurrentUser.Id
        };
        db.Invoices.Add(invoice);

        if (finalDue > 0m)
        {
            var hasOpenDebt =
                await db.Debts.AnyAsync(d => d.RentalId == rental.Id && d.BalanceUsd > 0m);
            if (!hasOpenDebt)
            {
                db.Debts.Add(new Debt
                {
                    RentalId = rental.Id,
                    FinalInvoice = invoice,
                    InitialAmountUsd = finalDue,
                    BalanceUsd = finalDue,
                    OpenedAt = DateTime.UtcNow
                });
            }
        }

        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        _selectedActive = null;
        ActiveGrid.SelectedItem = null;
        await RefreshAsync();
        if (!ViewAsync.StillHere(this))
            return;

        MessageBox.Show(
            finalDue > 0m
                ? "Location clôturée. La dette est dans « Dettes » ; la facture finale et les futurs règlements dans « Factures »."
                : "Location clôturée. La facture finale est dans « Factures ».",
            "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void BillWithoutClosing_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActive == null)
        {
            MessageBox.Show("Sélectionnez une location active à facturer.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var raw = (BillingAmountBox.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(raw, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            MessageBox.Show("Montant invalide. Saisissez un acompte positif.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var session = _services.GetRequiredService<SessionService>();
        if (session.CurrentUser == null)
            return;

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var rental = await db.Rentals
            .Include(r => r.Vehicle)
            .ThenInclude(v => v.Category)
            .FirstOrDefaultAsync(r => r.Id == _selectedActive.Id);
        if (rental == null || rental.Status != RentalStatus.Active)
        {
            MessageBox.Show("Cette location n’est plus active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            await RefreshAsync();
            return;
        }

        var issuedAt = DateTime.UtcNow;
        var (plannedDays, _, plannedBase, _, _) = RentalBilling.Compute(
            rental.StartDate,
            rental.PlannedEndDate,
            rental.PlannedEndDate,
            rental.DailyRateUsd);
        var penaltyRefEnd = RentalBilling.AdvanceInvoicePenaltyReferenceEnd(
            rental.PlannedEndDate, issuedAt, rental.ActualEndDate);
        var (_, extraDaysToDate, _, penaltyToDate, totalToDate) = RentalBilling.Compute(
            rental.StartDate,
            rental.PlannedEndDate,
            penaltyRefEnd,
            rental.DailyRateUsd);
        var alreadyBilled = await db.Invoices
            .Where(i => i.RentalId == rental.Id && i.Kind == InvoiceKind.Acompte)
            .SumAsync(i => i.TotalAmountUsd);
        var remainingDueToDate = Math.Max(0m, totalToDate - alreadyBilled);
        if (remainingDueToDate <= 0)
        {
            MessageBox.Show(
                $"Rien à facturer en acompte : le total dû à date ({totalToDate:N2} $) est déjà couvert par les acomptes ({alreadyBilled:N2} $).",
                "GVAL CarLoc",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (amount > remainingDueToDate)
        {
            MessageBox.Show(
                $"Montant trop élevé pour un acompte. Maximum à ce jour : {remainingDueToDate:N2} $\n" +
                $"(base {plannedBase:N2} $ + pénalité à date {penaltyToDate:N2} $ = {totalToDate:N2} $ ; déjà encaissé en acomptes : {alreadyBilled:N2} $).",
                "GVAL CarLoc",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var netAfterPayment = Math.Max(0m, totalToDate - (alreadyBilled + amount));
        var retourEff = rental.ActualEndDate.HasValue
            ? $" Retour effectif enregistré le {rental.ActualEndDate:dd/MM/yyyy} : la pénalité sur cet acompte est plafonnée à cette date si la facture est postérieure."
            : string.Empty;

        db.Invoices.Add(new Invoice
        {
            RentalId = rental.Id,
            Kind = InvoiceKind.Acompte,
            IssuedAt = issuedAt,
            PlannedDays = plannedDays,
            ExtraDays = extraDaysToDate,
            BaseAmountUsd = plannedBase,
            PenaltyAmountUsd = penaltyToDate,
            TotalAmountUsd = amount,
            Notes = $"Facture d'acompte émise avant clôture. " +
                    $"Base contractuelle (jours prévus): {plannedDays} jour(s) × {rental.DailyRateUsd:N2} $ = {plannedBase:N2} $. " +
                    $"Pénalité à date (retard, selon fin prévue et date de cette facture{((rental.ActualEndDate.HasValue) ? ", plafonnée au retour effectif si antérieur" : "")}): {extraDaysToDate} jour(s) × {rental.DailyRateUsd:N2} $ = {penaltyToDate:N2} $. " +
                    $"Total global à date (base + pénalité): {totalToDate:N2} $. " +
                    $"Acompte encaissé sur cette facture: {amount:N2} $. " +
                    $"Acomptes déjà encaissés avant cette facture: {alreadyBilled:N2} $. " +
                    $"Net restant à payer après cet acompte: {netAfterPayment:N2} $.{retourEff}",
            IssuedByUserId = session.CurrentUser.Id
        });

        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        MessageBox.Show("Acompte facturé. La location reste active jusqu’à la clôture.", "GVAL CarLoc",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void PrintReservationSlip_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActive == null)
        {
            MessageBox.Show("Sélectionnez une location active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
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

        var rental = await db.Rentals
            .Include(r => r.Client)
            .Include(r => r.Vehicle)
            .ThenInclude(v => v.Category)
            .FirstOrDefaultAsync(r => r.Id == _selectedActive.Id);

        if (rental == null || rental.Status != RentalStatus.Active)
        {
            MessageBox.Show("Cette location n’est plus active.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            await RefreshAsync();
            return;
        }

        var (_, _, baseAmt, _, _) = RentalBilling.Compute(
            rental.StartDate,
            rental.PlannedEndDate,
            rental.PlannedEndDate,
            rental.DailyRateUsd);

        var alreadyBilled = await db.Invoices
            .Where(i => i.RentalId == rental.Id)
            .SumAsync(i => i.TotalAmountUsd);
        var remaining = Math.Max(0m, baseAmt - alreadyBilled);

        var doc = PrintLayoutService.BuildReservationDocument(company, rental, baseAmt, alreadyBilled, remaining);
        PrintLayoutService.PrintDocument(doc, $"Bon de réservation GVAL n° {rental.Id}",
            path => PrintableExcelExportService.ExportReservationAsync(path, rental, company, baseAmt, alreadyBilled,
                remaining));
    }
}
