using System.Windows;
using GVAL.CarLoc.Services;
using GVAL.CarLoc.Views;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc;

public partial class MainWindow : Window
{
    private readonly IServiceProvider _services;
    private readonly SessionService _session;
    private bool _mustChangeCredentials;

    public MainWindow(IServiceProvider services)
    {
        _services = services;
        _session = services.GetRequiredService<SessionService>();
        InitializeComponent();
        ShowLogin();
    }

    private void ShowLogin()
    {
        _session.SignOut();
        _mustChangeCredentials = false;
        ShellGrid.Visibility = Visibility.Collapsed;
        LoginLayer.Visibility = Visibility.Visible;
        LoginHost.Content = new LoginView(_services, OnLoginSucceeded);
    }

    private void OnLoginSucceeded()
    {
        var u = _session.CurrentUser!;
        UserCaption.Text = $"{u.DisplayName} · {(u.Role == Models.UserRole.Admin ? "Administrateur" : "Caissier")}";
        AdminNavButton.Visibility = _session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        ReportsNavButton.Content = _session.IsAdmin ? "Rapports" : "Ma caisse";

        LoginLayer.Visibility = Visibility.Collapsed;
        ShellGrid.Visibility = Visibility.Visible;

        _mustChangeCredentials = u.MustChangePassword;
        if (_mustChangeCredentials)
            NavigateAccount(forced: true);
        else
            NavigateDashboard();
    }

    private void Logout_Click(object sender, RoutedEventArgs e) => ShowLogin();

    private bool EnsureCredentialsChanged()
    {
        if (!_mustChangeCredentials)
            return true;

        MessageBox.Show(
            "Vous devez d’abord personnaliser votre identifiant et votre mot de passe dans « Mon compte ».",
            "GVAL CarLoc",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
        NavigateAccount(forced: true);
        return false;
    }

    private void NavAccount_Click(object sender, RoutedEventArgs e) => NavigateAccount(forced: false);

    private void NavigateAccount(bool forced)
    {
        MainContent.Content = new AccountView(_services, forced, OnAccountUpdated);
    }

    private void OnAccountUpdated()
    {
        var u = _session.CurrentUser;
        if (u == null)
            return;

        UserCaption.Text = $"{u.DisplayName} · {(u.Role == Models.UserRole.Admin ? "Administrateur" : "Caissier")}";
        if (!u.MustChangePassword)
        {
            _mustChangeCredentials = false;
            ReportsNavButton.Content = _session.IsAdmin ? "Rapports" : "Ma caisse";
            if (MainContent.Content is AccountView)
                NavigateDashboard();
        }
    }

    private void NavDashboard_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureCredentialsChanged())
            return;
        NavigateDashboard();
    }

    private void NavClients_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureCredentialsChanged())
            return;
        MainContent.Content = new ClientsView(_services);
    }

    private void NavVehicles_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureCredentialsChanged())
            return;
        MainContent.Content = new VehiclesView(_services);
    }

    private void NavRentals_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureCredentialsChanged())
            return;
        MainContent.Content = new RentalsView(_services);
    }

    private void NavHistory_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureCredentialsChanged())
            return;
        MainContent.Content = new HistoryView(_services);
    }

    private void NavInvoices_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureCredentialsChanged())
            return;
        MainContent.Content = new InvoicesView(_services);
    }

    private void NavDebts_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureCredentialsChanged())
            return;
        MainContent.Content = new DebtsView(_services);
    }

    private void NavReports_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureCredentialsChanged())
            return;
        MainContent.Content = new ReportsView(_services);
    }

    private void NavAdmin_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureCredentialsChanged())
            return;

        if (!_session.IsAdmin)
        {
            MessageBox.Show("Accès réservé à l’administrateur.", "GVAL CarLoc", MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        MainContent.Content = new AdminView(_services);
    }

    private void NavigateDashboard() => MainContent.Content = new DashboardView(_services);
}
