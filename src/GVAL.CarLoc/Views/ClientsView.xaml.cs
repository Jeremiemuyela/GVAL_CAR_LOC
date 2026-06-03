using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace GVAL.CarLoc.Views;

public partial class ClientsView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly GridPaging<Client> _gridPaging;
    private readonly bool _canResetForm;
    private bool _suppressKindUi;
    private Guid _importSession = Guid.NewGuid();
    private string? _stagedRectoPath;
    private string? _stagedVersoPath;
    /// <summary>Null = création, sinon identifiant du client en cours d’édition.</summary>
    private int? _editingId;

    public ClientsView(IServiceProvider services)
    {
        _services = services;
        _suppressKindUi = true;
        InitializeComponent();
        _gridPaging = new GridPaging<Client>(Grid, GridPager);
        _suppressKindUi = false;
        _canResetForm = _services.GetRequiredService<SessionService>().IsAdmin;
        ResetFormButton.Visibility = _canResetForm ? Visibility.Visible : Visibility.Collapsed;
        UpdateKindPanels();
        Loaded += async (_, _) => await ReloadGridOnlyAsync();
    }

    private void ShowListMode()
    {
        ListHost.Visibility = Visibility.Visible;
        FormHost.Visibility = Visibility.Collapsed;
        _editingId = null;
    }

    private void ShowFormMode(bool isNew)
    {
        FormTitleText.Text = isNew ? "Nouveau client" : "Modifier le client";
        if (_canResetForm)
            ResetFormButton.Content = isNew ? "Réinitialiser le formulaire" : "Supprimer le client";
        ListHost.Visibility = Visibility.Collapsed;
        FormHost.Visibility = Visibility.Visible;
    }

    private void AddClient_Click(object sender, RoutedEventArgs e)
    {
        _editingId = null;
        _importSession = Guid.NewGuid();
        _stagedRectoPath = _stagedVersoPath = null;
        ClearFormFields();
        ShowFormMode(true);
    }

    private void EditClient_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not Client c)
            return;

        _editingId = c.Id;
        _importSession = Guid.NewGuid();
        _stagedRectoPath = _stagedVersoPath = null;
        FillFormFromClient(c);
        ShowFormMode(false);
    }

    private void BackToList_Click(object sender, RoutedEventArgs e) => ShowListMode();

    private void ResetForm_Click(object sender, RoutedEventArgs e)
    {
        if (!_canResetForm)
            return;

        if (_editingId == null)
        {
            ClearFormFields();
            return;
        }

        try
        {
            var clientId = _editingId.Value;
            var confirm = MessageBox.Show(
                "Supprimer ce client ?\n\nLa suppression est impossible s'il existe un historique de location.",
                "GVAL CarLoc",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
                return;

            using var db = _services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext();
            var c = db.Clients.FirstOrDefault(x => x.Id == clientId);
            if (c == null)
            {
                MessageBox.Show("Client introuvable.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
                ShowListMode();
                _ = ReloadGridOnlyAsync();
                return;
            }

            var hasHistory = db.Rentals.Any(r => r.ClientId == clientId);
            if (hasHistory)
            {
                MessageBox.Show(
                    "Ce client a un historique de location. Suppression impossible.",
                    "GVAL CarLoc",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            db.Clients.Remove(c);
            db.SaveChanges();

            ShowListMode();
            _ = ReloadGridOnlyAsync();
            MessageBox.Show("Client supprimé.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        EditClientButton.IsEnabled = Grid.SelectedItem is Client;
    }

    private void KindBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressKindUi)
            return;
        UpdateKindPanels();
    }

    private void UpdateKindPanels()
    {
        if (KindBox == null || IdDocPanel == null || RccmPanel == null || NameLabel == null || PhotosIdPanel == null)
            return;

        var isEnt = KindBox.SelectedIndex == 1;
        IdDocPanel.Visibility = isEnt ? Visibility.Collapsed : Visibility.Visible;
        RccmPanel.Visibility = isEnt ? Visibility.Visible : Visibility.Collapsed;
        PhotosIdPanel.Visibility = isEnt ? Visibility.Collapsed : Visibility.Visible;
        NameLabel.Text = isEnt ? "Raison sociale" : "Nom complet";
    }

    private static void LoadIdPreview(Image img, string? path)
    {
        img.Source = null;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        try
        {
            var full = Path.GetFullPath(path);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(full, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            img.Source = bmp;
        }
        catch
        {
            /* ignore */
        }
    }

    private void FillFormFromClient(Client c)
    {
        _suppressKindUi = true;
        try
        {
            KindBox.SelectedIndex = c.Kind == ClientKind.Entreprise ? 1 : 0;
            UpdateKindPanels();
        }
        finally
        {
            _suppressKindUi = false;
        }

        FullNameBox.Text = c.FullName;
        PhoneBox.Text = c.Phone;
        EmailBox.Text = c.Email ?? "";
        IdDocBox.Text = c.IdDocument ?? "";
        RccmBox.Text = c.RccmNumber ?? "";
        LoadIdPreview(RectoPreview, c.IdPhotoRectoPath);
        LoadIdPreview(VersoPreview, c.IdPhotoVersoPath);
    }

    private void ClearFormFields()
    {
        _importSession = Guid.NewGuid();
        _stagedRectoPath = _stagedVersoPath = null;

        _suppressKindUi = true;
        try
        {
            KindBox.SelectedIndex = 0;
            UpdateKindPanels();
        }
        finally
        {
            _suppressKindUi = false;
        }

        FullNameBox.Clear();
        PhoneBox.Clear();
        EmailBox.Clear();
        IdDocBox.Clear();
        RccmBox.Clear();
        RectoPreview.Source = null;
        VersoPreview.Source = null;

        Dispatcher.BeginInvoke(new Action(() => FullNameBox.Focus()), DispatcherPriority.Input);
    }

    private string? GetPendingPreviewPath(string side)
    {
        var dir = ClientDocumentStorage.GetPendingFolder(_importSession);
        if (!Directory.Exists(dir))
            return null;

        foreach (var f in Directory.EnumerateFiles(dir))
        {
            if (string.Equals(Path.GetFileNameWithoutExtension(f), side, StringComparison.OrdinalIgnoreCase))
                return f;
        }

        return null;
    }

    private void ImportRecto_Click(object sender, RoutedEventArgs e)
    {
        if (KindBox.SelectedIndex != 0)
            return;

        var dlg = new OpenFileDialog
        {
            Filter = "Images (JPG, PNG)|*.jpg;*.jpeg;*.png|Tous les fichiers|*.*",
            Title = "Choisir la photo recto de la pièce d’identité"
        };

        if (dlg.ShowDialog() != true)
            return;

        try
        {
            if (_editingId == null)
            {
                ClientDocumentStorage.CopyToPending(_importSession, "recto", dlg.FileName);
                _stagedRectoPath = null;
                LoadIdPreview(RectoPreview, GetPendingPreviewPath("recto"));
            }
            else
            {
                _stagedRectoPath = ClientDocumentStorage.CopyDirectToClient(_editingId.Value, "recto", dlg.FileName);
                LoadIdPreview(RectoPreview, _stagedRectoPath);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ImportVerso_Click(object sender, RoutedEventArgs e)
    {
        if (KindBox.SelectedIndex != 0)
            return;

        var dlg = new OpenFileDialog
        {
            Filter = "Images (JPG, PNG)|*.jpg;*.jpeg;*.png|Tous les fichiers|*.*",
            Title = "Choisir la photo verso de la pièce d’identité"
        };

        if (dlg.ShowDialog() != true)
            return;

        try
        {
            if (_editingId == null)
            {
                ClientDocumentStorage.CopyToPending(_importSession, "verso", dlg.FileName);
                _stagedVersoPath = null;
                LoadIdPreview(VersoPreview, GetPendingPreviewPath("verso"));
            }
            else
            {
                _stagedVersoPath = ClientDocumentStorage.CopyDirectToClient(_editingId.Value, "verso", dlg.FileName);
                LoadIdPreview(VersoPreview, _stagedVersoPath);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task ReloadGridOnlyAsync()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        if (!ViewAsync.StillHere(this))
            return;

        var list = await db.Clients.OrderByDescending(c => c.CreatedAt).ToListAsync();
        if (!ViewAsync.StillHere(this))
            return;

        _gridPaging.SetItems(list);
        EditClientButton.IsEnabled = false;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(FullNameBox.Text))
        {
            MessageBox.Show("Le nom (ou la raison sociale) est obligatoire.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!FieldValidators.TryValidatePhone(PhoneBox.Text, out var phone, out var phoneError))
        {
            MessageBox.Show(phoneError, "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!FieldValidators.TryValidateEmail(EmailBox.Text, required: false, out var email, out var emailError))
        {
            MessageBox.Show(emailError, "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var kind = KindBox.SelectedIndex == 1 ? ClientKind.Entreprise : ClientKind.Individu;
        if (kind == ClientKind.Entreprise && string.IsNullOrWhiteSpace(RccmBox.Text))
        {
            MessageBox.Show("Pour une entreprise, le numéro RCCM est obligatoire.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var factory = _services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        Client clientRef;

        if (_editingId == null)
        {
            clientRef = new Client
            {
                Kind = kind,
                FullName = FullNameBox.Text.Trim(),
                Phone = phone,
                Email = email,
                IdDocument = kind == ClientKind.Individu
                    ? (string.IsNullOrWhiteSpace(IdDocBox.Text) ? null : IdDocBox.Text.Trim())
                    : null,
                RccmNumber = kind == ClientKind.Entreprise
                    ? RccmBox.Text.Trim()
                    : null,
                CreatedAt = DateTime.UtcNow
            };
            db.Clients.Add(clientRef);
        }
        else
        {
            var c = await db.Clients.FindAsync(_editingId.Value);
            if (c == null)
            {
                MessageBox.Show("Client introuvable.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            clientRef = c;
            clientRef.Kind = kind;
            clientRef.FullName = FullNameBox.Text.Trim();
            clientRef.Phone = phone;
            clientRef.Email = email;
            clientRef.IdDocument = kind == ClientKind.Individu
                ? (string.IsNullOrWhiteSpace(IdDocBox.Text) ? null : IdDocBox.Text.Trim())
                : null;
            clientRef.RccmNumber = kind == ClientKind.Entreprise
                ? RccmBox.Text.Trim()
                : null;
        }

        if (kind == ClientKind.Entreprise)
        {
            clientRef.IdPhotoRectoPath = null;
            clientRef.IdPhotoVersoPath = null;
        }

        await db.SaveChangesAsync();
        if (!ViewAsync.StillHere(this))
            return;

        if (kind == ClientKind.Individu)
        {
            var session = _importSession;
            var (r, v) = ClientDocumentStorage.CommitPendingToClient(
                clientRef.Id,
                session,
                clientRef.IdPhotoRectoPath,
                clientRef.IdPhotoVersoPath);

            clientRef.IdPhotoRectoPath = r;
            clientRef.IdPhotoVersoPath = v;

            if (_editingId != null)
            {
                if (_stagedRectoPath != null)
                    clientRef.IdPhotoRectoPath = _stagedRectoPath;
                if (_stagedVersoPath != null)
                    clientRef.IdPhotoVersoPath = _stagedVersoPath;
            }

            await db.SaveChangesAsync();
        }

        if (!ViewAsync.StillHere(this))
            return;

        _importSession = Guid.NewGuid();
        _stagedRectoPath = _stagedVersoPath = null;

        ShowListMode();
        await ReloadGridOnlyAsync();
        MessageBox.Show("Client enregistré.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
