using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using GVAL.CarLoc.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc.Views;

public partial class InvoicesView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly SessionService _session;
    private readonly GridPaging<Invoice> _gridPaging;
    private Invoice? _selectedInvoice;

    public InvoicesView(IServiceProvider services)
    {
        _services = services;
        _session = services.GetRequiredService<SessionService>();
        InitializeComponent();
        _gridPaging = new GridPaging<Invoice>(Grid, GridPager);
        if (!_session.IsAdmin)
        {
            InvoicesIntroText.Text = "Mes factures.";
            EditInvoiceButton.Visibility = Visibility.Collapsed;
        }

        Loaded += async (_, _) => await ReloadInvoicesAsync();
    }

    private async Task ReloadInvoicesAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var q = db.Invoices
            .Include(i => i.Rental)
            .ThenInclude(r => r.Client)
            .Include(i => i.Rental)
            .ThenInclude(r => r.Vehicle)
            .ThenInclude(v => v.Category)
            .AsQueryable();
        if (!_session.IsAdmin && _session.CurrentUser != null)
            q = q.Where(i => i.IssuedByUserId == _session.CurrentUser.Id);

        var list = await q
            .OrderByDescending(i => i.IssuedAt)
            .ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        _gridPaging.SetItems(list);
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedInvoice = Grid.SelectedItem as Invoice;
        var sel = _selectedInvoice != null;
        PrintInvoiceButton.IsEnabled = sel;
        EditInvoiceButton.IsEnabled = _session.IsAdmin && _selectedInvoice is { Kind: var k } &&
                                      k != InvoiceKind.ReglementDette;
    }

    private async void EditInvoice_Click(object sender, RoutedEventArgs e)
    {
        if (!_session.IsAdmin || _selectedInvoice == null)
            return;

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        var dlg = new EditInvoiceWindow(factory, _selectedInvoice.Id)
        {
            Owner = Application.Current.MainWindow
        };
        if (dlg.ShowDialog() != true)
            return;

        await ReloadInvoicesAsync();
    }

    private async void PrintInvoice_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedInvoice == null)
            return;

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        var company = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1);
        if (company == null)
        {
            MessageBox.Show("Profil société introuvable. Complétez l’administration (en-tête).", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var inv = await db.Invoices
            .Include(i => i.Rental)
            .ThenInclude(r => r.Client)
            .Include(i => i.Rental)
            .ThenInclude(r => r.Vehicle)
            .ThenInclude(v => v.Category)
            .FirstOrDefaultAsync(i => i.Id == _selectedInvoice.Id);

        if (inv == null)
            return;

        if (!_session.IsAdmin && _session.CurrentUser != null && inv.IssuedByUserId != _session.CurrentUser.Id)
        {
            MessageBox.Show("Vous ne pouvez imprimer que les factures que vous avez émises.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var acompteSum = await db.Invoices
            .Where(i => i.RentalId == inv.RentalId && i.Kind == InvoiceKind.Acompte)
            .SumAsync(i => i.TotalAmountUsd);
        var acompteBeforeCurrent = await db.Invoices
            .Where(i => i.RentalId == inv.RentalId
                        && i.Kind == InvoiceKind.Acompte
                        && (i.IssuedAt < inv.IssuedAt || (i.IssuedAt == inv.IssuedAt && i.Id < inv.Id)))
            .SumAsync(i => i.TotalAmountUsd);

        DebtSettlementPrintInfo? debtPrint = null;
        if (inv.Kind == InvoiceKind.ReglementDette)
            debtPrint = await DebtSettlementPrintInfo.LoadAsync(db, inv);

        var doc = PrintLayoutService.BuildInvoiceDocument(company, inv, acompteSum, acompteBeforeCurrent, debtPrint);
        PrintLayoutService.PrintDocument(doc, $"Facture GVAL n° {inv.Id}",
            path => PrintableExcelExportService.ExportInvoiceAsync(path, inv, company, acompteSum,
                acompteBeforeCurrent, debtPrint));
    }
}
