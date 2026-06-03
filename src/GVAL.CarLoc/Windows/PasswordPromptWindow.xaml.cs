using System.Windows;
using GVAL.CarLoc.Services;

namespace GVAL.CarLoc.Windows;

public partial class PasswordPromptWindow : Window
{
    public string Password { get; private set; } = string.Empty;

    public PasswordPromptWindow(string prompt)
    {
        InitializeComponent();
        PromptText.Text = prompt;
        Loaded += (_, _) => PasswordBox.Focus();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var pwd = PasswordBox.Password;
        var confirm = ConfirmBox.Password;
        if (!FieldValidators.TryValidatePassword(pwd, out var error))
        {
            MessageBox.Show(error, "GVAL CarLoc", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (pwd != confirm)
        {
            MessageBox.Show("La confirmation ne correspond pas.", "GVAL CarLoc",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Password = pwd;
        DialogResult = true;
    }
}
