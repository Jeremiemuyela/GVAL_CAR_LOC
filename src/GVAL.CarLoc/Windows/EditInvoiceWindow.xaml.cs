using System.Globalization;
using System.Windows;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Windows;

public partial class EditInvoiceWindow : Window
{
    private readonly IDbContextFactory<AppDbContext> _factory;
    private readonly int _invoiceId;

    public EditInvoiceWindow(IDbContextFactory<AppDbContext> factory, int invoiceId)
    {
        _factory = factory;
        _invoiceId = invoiceId;
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var inv = await db.Invoices
            .Include(i => i.Rental)
            .ThenInclude(r => r.Client)
            .FirstOrDefaultAsync(i => i.Id == _invoiceId);
        if (inv == null)
        {
            MessageBox.Show("Facture introuvable.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            Close();
            return;
        }

        HeaderText.Text = $"Facture n° {inv.Id}";
        SubHeaderText.Text = $"{inv.TypeLibelle} — {inv.Rental.Client.FullName}";
        PlannedDaysBox.Text = inv.PlannedDays.ToString(CultureInfo.InvariantCulture);
        ExtraDaysBox.Text = inv.ExtraDays.ToString(CultureInfo.InvariantCulture);
        BaseAmountBox.Text = inv.BaseAmountUsd.ToString("N2", CultureInfo.InvariantCulture);
        PenaltyAmountBox.Text = inv.PenaltyAmountUsd.ToString("N2", CultureInfo.InvariantCulture);
        TotalAmountBox.Text = inv.TotalAmountUsd.ToString("N2", CultureInfo.InvariantCulture);
        NotesBox.Text = inv.Notes ?? string.Empty;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse((PlannedDaysBox.Text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture,
                out var planned) || planned < 1)
        {
            MessageBox.Show("Jours prévus : entier ≥ 1.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse((ExtraDaysBox.Text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture,
                out var extra) || extra < 0)
        {
            MessageBox.Show("Jours supplémentaires : entier ≥ 0.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        static bool TryMoney(string? s, out decimal v)
        {
            var t = (s ?? string.Empty).Trim().Replace(',', '.');
            return decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out v);
        }

        if (!TryMoney(BaseAmountBox.Text, out var baseAmt) || baseAmt < 0)
        {
            MessageBox.Show("Montant de base invalide.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryMoney(PenaltyAmountBox.Text, out var pen) || pen < 0)
        {
            MessageBox.Show("Pénalité invalide.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryMoney(TotalAmountBox.Text, out var total) || total < 0)
        {
            MessageBox.Show("Montant versé invalide.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await using var db = await _factory.CreateDbContextAsync();
            var inv = await db.Invoices.FirstOrDefaultAsync(i => i.Id == _invoiceId);
            if (inv == null)
            {
                MessageBox.Show("Facture introuvable.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            inv.PlannedDays = planned;
            inv.ExtraDays = extra;
            inv.BaseAmountUsd = baseAmt;
            inv.PenaltyAmountUsd = pen;
            inv.TotalAmountUsd = total;
            inv.Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim();
            inv.ManualOverride = true;

            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "GVAL CarLoc — Enregistrement", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
        Close();
    }
}
