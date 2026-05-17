using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc.Views;

public partial class AccountView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly bool _forcedChange;
    private readonly Action? _onCredentialsUpdated;

    public AccountView(IServiceProvider services, bool forcedChange = false, Action? onCredentialsUpdated = null)
    {
        _services = services;
        _forcedChange = forcedChange;
        _onCredentialsUpdated = onCredentialsUpdated;
        InitializeComponent();
        Loaded += (_, _) => LoadCurrentUser();
    }

    private void LoadCurrentUser()
    {
        var session = _services.GetRequiredService<SessionService>();
        var user = session.CurrentUser;
        if (user == null)
            return;

        ForcedChangeNotice.Visibility = _forcedChange ? Visibility.Visible : Visibility.Collapsed;
        DisplayNameBox.Text = user.DisplayName;
        UsernameBox.Text = user.Username;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var session = _services.GetRequiredService<SessionService>();
        var user = session.CurrentUser;
        if (user == null)
            return;

        if (!FieldValidators.TryValidateUsername(UsernameBox.Text, out var newUsername, out var userErr))
        {
            ShowError(userErr);
            return;
        }

        var displayName = DisplayNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
        {
            ShowError("Le nom affiché est obligatoire.");
            return;
        }

        var currentPwd = CurrentPasswordBox.Password;
        var newPwd = NewPasswordBox.Password;
        var confirmPwd = ConfirmPasswordBox.Password;

        if (string.IsNullOrEmpty(currentPwd))
        {
            ShowError("Saisissez votre mot de passe actuel.");
            return;
        }

        var changingPassword = !string.IsNullOrEmpty(newPwd) || !string.IsNullOrEmpty(confirmPwd);
        if (_forcedChange || changingPassword)
        {
            if (!FieldValidators.TryValidatePassword(newPwd, out var pwdErr))
            {
                ShowError(pwdErr);
                return;
            }

            if (newPwd != confirmPwd)
            {
                ShowError("La confirmation du mot de passe ne correspond pas.");
                return;
            }
        }

        var auth = _services.GetRequiredService<AuthService>();
        var (ok, error) = await auth.UpdateAccountAsync(
            user.Id,
            currentPwd,
            newUsername,
            changingPassword || _forcedChange ? newPwd : null,
            displayName);

        if (!ok)
        {
            ShowError(error);
            return;
        }

        var refreshed = await auth.GetUserByIdAsync(user.Id);
        if (refreshed != null)
            session.SignIn(refreshed);

        MessageBox.Show("Compte mis à jour.", "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Information);
        CurrentPasswordBox.Clear();
        NewPasswordBox.Clear();
        ConfirmPasswordBox.Clear();
        _onCredentialsUpdated?.Invoke();
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
