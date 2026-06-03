using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc.Views;

public partial class VehiclesView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly GridPaging<Vehicle> _gridPaging;
    private Vehicle? _selectedVehicle;
    private int? _editingVehicleId;

    public VehiclesView(IServiceProvider services)
    {
        _services = services;
        InitializeComponent();
        _gridPaging = new GridPaging<Vehicle>(Grid, GridPager);
        Loaded += async (_, _) =>
        {
            var session = _services.GetRequiredService<SessionService>();
            AddVehicleButton.Visibility = session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
            EditVehicleButton.Visibility = session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
            ToggleVehicleActiveButton.Visibility = session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
            DeleteVehicleButton.Visibility = session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;

            var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
            await using var db = await factory.CreateDbContextAsync();
            if (!ViewAsync.StillHere(this))
                return;

            CategoryBox.ItemsSource = await db.VehicleCategories.OrderBy(c => c.Name).ToListAsync();
            if (!ViewAsync.StillHere(this))
                return;

            if (CategoryBox.Items.Count > 0)
                CategoryBox.SelectedIndex = 0;

            await ReloadGridAsync();
        };
    }

    private void OpenForm_Click(object sender, RoutedEventArgs e)
    {
        if (!_services.GetRequiredService<SessionService>().IsAdmin)
        {
            MessageBox.Show("Seul un administrateur peut ajouter des véhicules.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        ListHost.Visibility = Visibility.Collapsed;
        FormHost.Visibility = Visibility.Visible;
        _editingVehicleId = null;
        FormTitleText.Text = "Nouveau véhicule";
        SaveVehicleButton.Content = "Enregistrer le véhicule";
        Clear_Click(sender, e);
    }

    private async void EditVehicle_Click(object sender, RoutedEventArgs e)
    {
        if (!_services.GetRequiredService<SessionService>().IsAdmin)
            return;

        if (_selectedVehicle == null)
        {
            MessageBox.Show("Sélectionnez un véhicule à modifier.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var vehicle = await db.Vehicles
            .Include(v => v.Category)
            .FirstOrDefaultAsync(v => v.Id == _selectedVehicle.Id);
        if (vehicle == null)
        {
            await ReloadGridAsync();
            return;
        }

        ListHost.Visibility = Visibility.Collapsed;
        FormHost.Visibility = Visibility.Visible;
        _editingVehicleId = vehicle.Id;
        FormTitleText.Text = "Modifier le véhicule";
        SaveVehicleButton.Content = "Enregistrer les modifications";
        CategoryBox.SelectedValuePath = "Id";
        CategoryBox.SelectedValue = vehicle.CategoryId;
        ModelBox.ItemsSource = VehicleCatalog.ModelsFor(vehicle.Category.Name).ToList();
        if (ModelBox.Items.Contains(vehicle.BrandModel))
            ModelBox.SelectedItem = vehicle.BrandModel;
        else
            ModelBox.Text = vehicle.BrandModel;
        PlateBox.Text = vehicle.LicensePlate;
    }

    private void BackToList_Click(object sender, RoutedEventArgs e)
    {
        FormHost.Visibility = Visibility.Collapsed;
        ListHost.Visibility = Visibility.Visible;
        _editingVehicleId = null;
        FormTitleText.Text = "Nouveau véhicule";
        SaveVehicleButton.Content = "Enregistrer le véhicule";
    }

    private void CategoryBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CategoryBox.SelectedItem is not VehicleCategory c)
        {
            ModelBox.ItemsSource = null;
            return;
        }

        ModelBox.ItemsSource = VehicleCatalog.ModelsFor(c.Name).ToList();
        if (ModelBox.Items.Count > 0)
            ModelBox.SelectedIndex = 0;
    }

    private async Task ReloadGridAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var list = await db.Vehicles
            .Include(v => v.Category)
            .OrderBy(v => v.Category.Name)
            .ThenBy(v => v.BrandModel)
            .ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        _gridPaging.SetItems(list);
        _selectedVehicle = null;
        EditVehicleButton.IsEnabled = false;
        ToggleVehicleActiveButton.IsEnabled = false;
        DeleteVehicleButton.IsEnabled = false;
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedVehicle = Grid.SelectedItem as Vehicle;
        var canManage = _services.GetRequiredService<SessionService>().IsAdmin && _selectedVehicle != null;
        var canManageSelected = canManage && _selectedVehicle is { Status: not VehicleStatus.Deleted };
        EditVehicleButton.IsEnabled = canManageSelected;
        ToggleVehicleActiveButton.IsEnabled = canManageSelected;
        DeleteVehicleButton.IsEnabled = canManage;
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        PlateBox.Clear();
        ModelBox.SelectedItem = null;
        if (CategoryBox.Items.Count > 0)
            CategoryBox.SelectedIndex = 0;
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        if (!_services.GetRequiredService<SessionService>().IsAdmin)
        {
            MessageBox.Show("Seul un administrateur peut enregistrer un véhicule.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (CategoryBox.SelectedItem is not VehicleCategory cat)
        {
            MessageBox.Show("Choisissez une catégorie.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (ModelBox.SelectedItem is not string model)
        {
            MessageBox.Show("Choisissez un modèle dans la liste.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(PlateBox.Text))
        {
            MessageBox.Show("Indiquez l’immatriculation.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var plate = PlateBox.Text.Trim().ToUpperInvariant();
        if (await db.Vehicles.AnyAsync(v => v.LicensePlate == plate && (_editingVehicleId == null || v.Id != _editingVehicleId.Value)))
        {
            MessageBox.Show("Cette immatriculation existe déjà.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var edited = _editingVehicleId != null;
        if (!edited)
        {
            db.Vehicles.Add(new Vehicle
            {
                CategoryId = cat.Id,
                BrandModel = model,
                LicensePlate = plate,
                Status = VehicleStatus.Active
            });
        }
        else
        {
            var editingId = _editingVehicleId!.Value;
            var existing = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == editingId);
            if (existing == null)
            {
                MessageBox.Show("Véhicule introuvable.", "GVAL CarLoc", MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                await ReloadGridAsync();
                BackToList_Click(sender, e);
                return;
            }

            existing.CategoryId = cat.Id;
            existing.BrandModel = model;
            existing.LicensePlate = plate;
        }

        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        await ReloadGridAsync();
        if (!ViewAsync.StillHere(this))
            return;

        Clear_Click(sender, e);
        BackToList_Click(sender, e);
        MessageBox.Show(edited ? "Véhicule modifié." : "Véhicule enregistré.", "GVAL CarLoc",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void ToggleVehicleActive_Click(object sender, RoutedEventArgs e)
    {
        if (!_services.GetRequiredService<SessionService>().IsAdmin || _selectedVehicle == null)
            return;

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == _selectedVehicle.Id);
        if (vehicle == null)
        {
            await ReloadGridAsync();
            return;
        }

        if (vehicle.Status == VehicleStatus.Deleted)
        {
            MessageBox.Show("Ce véhicule est supprimé. Action impossible.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (vehicle.Status == VehicleStatus.Active)
        {
            var hasActiveRental = await db.Rentals.AnyAsync(r => r.VehicleId == vehicle.Id && r.Status == RentalStatus.Active);
            if (hasActiveRental)
            {
                MessageBox.Show("Impossible de désactiver ce véhicule : une location active l’utilise.", "GVAL CarLoc",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        vehicle.Status = vehicle.Status == VehicleStatus.Active
            ? VehicleStatus.Disabled
            : VehicleStatus.Active;
        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        await ReloadGridAsync();
        if (!ViewAsync.StillHere(this))
            return;

        MessageBox.Show(vehicle.Status == VehicleStatus.Active ? "Véhicule réactivé." : "Véhicule désactivé.", "GVAL CarLoc",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void DeleteVehicle_Click(object sender, RoutedEventArgs e)
    {
        if (!_services.GetRequiredService<SessionService>().IsAdmin || _selectedVehicle == null)
            return;

        var confirm = MessageBox.Show(
            "Supprimer ce véhicule ?\n\nLa suppression physique n’est possible que s’il n’a aucun historique de location.",
            "GVAL CarLoc", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
            return;

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == _selectedVehicle.Id);
        if (vehicle == null)
        {
            await ReloadGridAsync();
            return;
        }

        var hasActiveRental = await db.Rentals.AnyAsync(r => r.VehicleId == vehicle.Id && r.Status == RentalStatus.Active);
        if (hasActiveRental)
        {
            MessageBox.Show("Ce véhicule est actuellement loué. Impossible de le supprimer.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var hasHistory = await db.Rentals.AnyAsync(r => r.VehicleId == vehicle.Id);
        if (hasHistory)
        {
            vehicle.Status = VehicleStatus.Deleted;
            await db.SaveChangesAsync();
        }
        else
        {
            db.Vehicles.Remove(vehicle);
            await db.SaveChangesAsync();
        }
        if (!ViewAsync.StillHere(this))
            return;

        await ReloadGridAsync();
        if (!ViewAsync.StillHere(this))
            return;

        MessageBox.Show(
            hasHistory
                ? "Ce véhicule a un historique. Il est maintenant marqué supprimé (croix rouge)."
                : "Véhicule supprimé définitivement.",
            "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
