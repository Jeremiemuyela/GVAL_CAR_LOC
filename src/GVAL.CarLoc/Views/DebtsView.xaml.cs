using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc.Views;

public partial class DebtsView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly SessionService _session;
    private readonly GridPaging<Debt> _debtsGridPaging;
    private Debt? _selectedDebt;

    public DebtsView(IServiceProvider services)
    {
        _services = services;
        _session = services.GetRequiredService<SessionService>();
        InitializeComponent();
        _debtsGridPaging = new GridPaging<Debt>(DebtsGrid, DebtsGridPager);
        if (!_session.IsAdmin)
            DebtsPageTitle.Text = "Mes dettes clients";
        Loaded += async (_, _) => await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var query = db.Debts
            .Include(d => d.Rental)
            .ThenInclude(r => r.Client)
            .Include(d => d.Rental)
            .ThenInclude(r => r.Vehicle)
            .Where(d => d.BalanceUsd > 0m);

        if (!_session.IsAdmin && _session.CurrentUser != null)
        {
            var uid = _session.CurrentUser.Id;
            query = query.Where(d =>
                db.Invoices.Any(i => i.Id == d.FinalInvoiceId && i.IssuedByUserId == uid));
        }

        var list = await query.OrderByDescending(d => d.OpenedAt).ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        _debtsGridPaging.SetItems(list);
        _selectedDebt = null;
        PaymentAmountBox.Clear();
    }

    private void DebtsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedDebt = DebtsGrid.SelectedItem as Debt;
        if (_selectedDebt != null)
            PaymentAmountBox.Text = _selectedDebt.BalanceUsd.ToString("N2", CultureInfo.InvariantCulture);
        else
            PaymentAmountBox.Clear();
    }

    private async void PayDebt_Click(object sender, RoutedEventArgs e)
    {
        await ApplyPaymentAsync(useFullBalance: false);
    }

    private async void SettleFullDebt_Click(object sender, RoutedEventArgs e)
    {
        await ApplyPaymentAsync(useFullBalance: true);
    }

    private async Task ApplyPaymentAsync(bool useFullBalance)
    {
        if (_selectedDebt == null)
        {
            MessageBox.Show("Sélectionnez une dette dans le tableau.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var session = _services.GetRequiredService<SessionService>();
        if (session.CurrentUser == null)
            return;

        decimal amount;
        if (useFullBalance)
        {
            amount = _selectedDebt.BalanceUsd;
        }
        else
        {
            var raw = (PaymentAmountBox.Text ?? string.Empty).Trim().Replace(',', '.');
            if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out amount) || amount <= 0m)
            {
                MessageBox.Show("Indiquez un montant USD positif.", "GVAL CarLoc", MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        var debt = await db.Debts
            .Include(d => d.Rental)
            .ThenInclude(r => r.Client)
            .Include(d => d.Rental)
            .ThenInclude(r => r.Vehicle)
            .FirstOrDefaultAsync(d => d.Id == _selectedDebt.Id);
        if (debt == null || debt.BalanceUsd <= 0m)
        {
            MessageBox.Show("Cette dette n’est plus ouverte.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Information);
            await RefreshAsync();
            return;
        }

        var pay = Math.Min(amount, debt.BalanceUsd);
        if (pay <= 0m)
            return;

        var finalInvoice = await db.Invoices.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == debt.FinalInvoiceId);
        if (finalInvoice == null)
        {
            MessageBox.Show("Facture finale liée à la dette introuvable.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var acomptesAvantCloture = await db.Invoices.AsNoTracking()
            .Where(i => i.RentalId == debt.RentalId && i.Kind == InvoiceKind.Acompte)
            .SumAsync(i => i.TotalAmountUsd);

        var soldeApresPaiement = debt.BalanceUsd - pay;
        var cl = debt.Rental.Client;
        var v = debt.Rental.Vehicle;
        var notes = DebtSettlementPrintInfo.BuildNotesForNewPayment(
            debt, debt.Rental, cl, v, finalInvoice, acomptesAvantCloture, pay, soldeApresPaiement);

        debt.BalanceUsd -= pay;
        if (debt.BalanceUsd <= 0m)
        {
            debt.BalanceUsd = 0m;
            debt.SettledAt = DateTime.UtcNow;
        }

        db.Invoices.Add(new Invoice
        {
            RentalId = debt.RentalId,
            Kind = InvoiceKind.ReglementDette,
            IssuedAt = DateTime.UtcNow,
            PlannedDays = 0,
            ExtraDays = 0,
            BaseAmountUsd = 0m,
            PenaltyAmountUsd = 0m,
            TotalAmountUsd = pay,
            Notes = notes,
            IssuedByUserId = session.CurrentUser.Id
        });

        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        await RefreshAsync();
        if (!ViewAsync.StillHere(this))
            return;

        MessageBox.Show(
            debt.BalanceUsd <= 0m
                ? "Dette soldée. Les règlements restent visibles dans « Factures » (type Règlement dette)."
                : $"Paiement enregistré. Solde restant : {debt.BalanceUsd:N2} $.",
            "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
