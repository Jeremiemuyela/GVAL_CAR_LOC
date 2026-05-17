using System.Linq;
using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace GVAL.CarLoc.Views;

public partial class AdminView : UserControl
{
    private readonly IServiceProvider _services;

    public AdminView(IServiceProvider services)
    {
        _services = services;
        InitializeComponent();
        Loaded += async (_, _) => await LoadAllAsync();
    }

    private void ShowHubOnly()
    {
        HubHost.Visibility = Visibility.Visible;
        CompanyHost.Visibility = Visibility.Collapsed;
        RatesHost.Visibility = Visibility.Collapsed;
        UsersHost.Visibility = Visibility.Collapsed;
    }

    private void OpenCompany_Click(object sender, RoutedEventArgs e)
    {
        HubHost.Visibility = Visibility.Collapsed;
        CompanyHost.Visibility = Visibility.Visible;
        RatesHost.Visibility = Visibility.Collapsed;
        UsersHost.Visibility = Visibility.Collapsed;
    }

    private void OpenRates_Click(object sender, RoutedEventArgs e)
    {
        HubHost.Visibility = Visibility.Collapsed;
        CompanyHost.Visibility = Visibility.Collapsed;
        RatesHost.Visibility = Visibility.Visible;
        UsersHost.Visibility = Visibility.Collapsed;
    }

    private void OpenUsers_Click(object sender, RoutedEventArgs e)
    {
        HubHost.Visibility = Visibility.Collapsed;
        CompanyHost.Visibility = Visibility.Collapsed;
        RatesHost.Visibility = Visibility.Collapsed;
        UsersHost.Visibility = Visibility.Visible;
    }

    private void BackToHub_Click(object sender, RoutedEventArgs e) => ShowHubOnly();

    private async void ExportExcel_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Exporter les données",
            Filter = "Classeur Excel (*.xlsx)|*.xlsx",
            DefaultExt = ".xlsx",
            FileName = $"GVAL_CarLoc_export_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
            AddExtension = true
        };

        if (dlg.ShowDialog() != true)
            return;

        try
        {
            var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
            await AdminExcelExportService.ExportToFileAsync(factory, dlg.FileName);
            MessageBox.Show("Export terminé.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "GVAL CarLoc — Export Excel", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task LoadAllAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var company = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1);
        if (!ViewAsync.StillHere(this))
            return;

        if (company != null)
        {
            LegalNameBox.Text = company.LegalName;
            ActivityLineBox.Text = company.ActivityLine;
            LegalFormBox.Text = company.LegalForm;
            AddressLineBox.Text = company.AddressLine ?? "";
            CityLineBox.Text = company.CityLine ?? "";
            PhoneBox.Text = company.Phone ?? "";
            EmailBox.Text = company.Email ?? "";
            RccmBox.Text = company.Rccm ?? "";
            NifTaxBox.Text = company.NifTax ?? "";
            LogoPathBox.Text = company.LogoFilePath ?? "";
            AdminNotesBox.Text = company.AdminPrintableNotes ?? "";
        }

        await LoadRatesSectionAsync(db);
        if (!ViewAsync.StillHere(this))
            return;

        var users = await db.Users.OrderBy(u => u.Username).ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        UsersGrid.ItemsSource = users.Select(u => new
        {
            u.Username,
            u.DisplayName,
            Role = u.Role == UserRole.Admin ? "Administrateur" : "Caissier"
        }).ToList();
    }

    private async Task LoadRatesSectionAsync(AppDbContext db)
    {
        var categories = await db.VehicleCategories
            .OrderBy(c => c.Name)
            .ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        CategoriesGrid.ItemsSource = categories;
        VehicleCategoryBox.ItemsSource = categories;
        if (categories.Count > 0)
            VehicleCategoryBox.SelectedIndex = 0;
    }

    private void PickLogo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Images|*.png;*.jpg;*.jpeg|Tous les fichiers|*.*",
            Title = "Choisir le logo pour les impressions"
        };
        if (dlg.ShowDialog() != true)
            return;

        try
        {
            LogoPathBox.Text = CompanyBrandingStorage.CopyLogoFromFile(dlg.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void SaveCompany_Click(object sender, RoutedEventArgs e)
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var row = await db.CompanySettings.FindAsync(1);
        if (row == null)
        {
            row = new CompanySettings { Id = 1 };
            db.CompanySettings.Add(row);
        }

        row.LegalName = LegalNameBox.Text.Trim();
        row.ActivityLine = ActivityLineBox.Text.Trim();
        row.LegalForm = LegalFormBox.Text.Trim();
        row.AddressLine = string.IsNullOrWhiteSpace(AddressLineBox.Text) ? null : AddressLineBox.Text.Trim();
        row.CityLine = string.IsNullOrWhiteSpace(CityLineBox.Text) ? null : CityLineBox.Text.Trim();

        if (!string.IsNullOrWhiteSpace(PhoneBox.Text))
        {
            if (!FieldValidators.TryValidatePhone(PhoneBox.Text, out var companyPhone, out var phoneError))
            {
                MessageBox.Show(phoneError, "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            row.Phone = companyPhone;
        }
        else
            row.Phone = null;

        if (!FieldValidators.TryValidateEmail(EmailBox.Text, required: false, out var companyEmail, out var emailError))
        {
            MessageBox.Show(emailError, "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        row.Email = companyEmail;
        row.Rccm = string.IsNullOrWhiteSpace(RccmBox.Text) ? null : RccmBox.Text.Trim();
        row.NifTax = string.IsNullOrWhiteSpace(NifTaxBox.Text) ? null : NifTaxBox.Text.Trim();
        row.LogoFilePath = string.IsNullOrWhiteSpace(LogoPathBox.Text) ? null : LogoPathBox.Text.Trim();
        row.AdminPrintableNotes = string.IsNullOrWhiteSpace(AdminNotesBox.Text) ? null : AdminNotesBox.Text;

        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        MessageBox.Show("En-tête et texte enregistrés.", "GVAL CarLoc", MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private async void PrintAdminNotes_Click(object sender, RoutedEventArgs e)
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var company = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1);
        if (company == null)
        {
            MessageBox.Show("Profil société introuvable.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var body = AdminNotesBox.Text;
        var doc = PrintLayoutService.BuildAdminPrintableDocument(company, body);
        PrintLayoutService.PrintDocument(doc, "Document administratif GVAL",
            path => PrintableExcelExportService.ExportAdminDocumentAsync(path, body, company));
    }

    private async void PrintBlankSheet_Click(object sender, RoutedEventArgs e)
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var company = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1);
        if (company == null)
        {
            MessageBox.Show("Profil société introuvable.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var doc = PrintLayoutService.BuildBlankLetterheadDocument(company);
        PrintLayoutService.PrintDocument(doc, "Feuille vierge GVAL");
    }

    private async void PrintBlankInvoice_Click(object sender, RoutedEventArgs e)
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var company = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1);
        if (company == null)
        {
            MessageBox.Show("Profil société introuvable.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var doc = PrintLayoutService.BuildBlankInvoiceTemplateDocument(company);
        PrintLayoutService.PrintDocument(doc, "Facture vierge GVAL");
    }

    private void CategoriesGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;
        if (e.EditingElement is TextBox tb && decimal.TryParse(tb.Text.Replace(',', '.'),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var v) && v >= 0)
        {
            if (e.Row.Item is VehicleCategory c)
                c.DailyRateUsd = v;
        }
    }

    private async void SaveRates_Click(object sender, RoutedEventArgs e)
    {
        if (CategoriesGrid.ItemsSource is not IEnumerable<VehicleCategory> rows)
            return;

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        foreach (var item in rows)
        {
            var tracked = await db.VehicleCategories.FindAsync(item.Id);
            if (tracked != null)
                tracked.DailyRateUsd = item.DailyRateUsd;
        }

        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        MessageBox.Show("Tarifs enregistrés.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void AddCategory_Click(object sender, RoutedEventArgs e)
    {
        var name = (NewCategoryNameBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Indiquez le nom du type/catégorie.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var rawRate = (NewCategoryRateBox.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(rawRate, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var rate) || rate < 0)
        {
            MessageBox.Show("Tarif invalide. Saisissez un montant USD valide (>= 0).", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var exists = await db.VehicleCategories.AnyAsync(c => c.Name.ToLower() == name.ToLower());
        if (exists)
        {
            MessageBox.Show("Cette catégorie existe déjà.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        db.VehicleCategories.Add(new VehicleCategory
        {
            Name = name,
            DailyRateUsd = rate
        });

        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        await LoadRatesSectionAsync(db);
        if (!ViewAsync.StillHere(this))
            return;

        NewCategoryNameBox.Clear();
        NewCategoryRateBox.Clear();
        MessageBox.Show("Type de véhicule ajouté.", "GVAL CarLoc", MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private async void AddVehicle_Click(object sender, RoutedEventArgs e)
    {
        if (VehicleCategoryBox.SelectedItem is not VehicleCategory selectedCategory)
        {
            MessageBox.Show("Choisissez d’abord un type/catégorie.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var plate = (VehiclePlateBox.Text ?? string.Empty).Trim().ToUpperInvariant();
        var model = (VehicleModelBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(plate) || string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show("Saisissez l’immatriculation et la marque/modèle.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var exists = await db.Vehicles.AnyAsync(v => v.LicensePlate.ToUpper() == plate);
        if (exists)
        {
            MessageBox.Show("Un véhicule avec cette immatriculation existe déjà.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        db.Vehicles.Add(new Vehicle
        {
            CategoryId = selectedCategory.Id,
            LicensePlate = plate,
            BrandModel = model,
            Status = VehicleStatus.Active
        });

        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        VehiclePlateBox.Clear();
        VehicleModelBox.Clear();
        MessageBox.Show("Véhicule ajouté.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
