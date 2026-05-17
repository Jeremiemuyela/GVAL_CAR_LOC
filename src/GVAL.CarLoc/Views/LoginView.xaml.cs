using System.Windows;
using System.Windows.Controls;
using GVAL.CarLoc.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc.Views;

public partial class LoginView : UserControl
{
    private readonly IServiceProvider _services;
    private readonly Action _onSuccess;

    public LoginView(IServiceProvider services, Action onSuccess)
    {
        _services = services;
        _onSuccess = onSuccess;
        InitializeComponent();
        Loaded += (_, _) => UsernameBox.Focus();
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        var auth = _services.GetRequiredService<AuthService>();
        var session = _services.GetRequiredService<SessionService>();

        var user = await auth.LoginAsync(UsernameBox.Text, PasswordBox.Password);
        if (user == null)
        {
            ErrorText.Text = "Identifiant ou mot de passe incorrect.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        session.SignIn(user);
        await Dispatcher.InvokeAsync(_onSuccess);
    }
}
