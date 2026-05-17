using System.Text;
using System.Windows;
using System.Windows.Threading;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GVAL.CarLoc;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = default!;

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            args.SetObserved();
        };
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            var detail = new StringBuilder(e.Exception.Message);
            for (var inner = e.Exception.InnerException; inner != null; inner = inner.InnerException)
                detail.Append("\n\n→ ").Append(inner.Message);

            MessageBox.Show(
                "Une erreur s’est produite. Détail technique :\n\n" + detail,
                "GVAL CarLoc",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch
        {
            // ignore
        }

        e.Handled = true;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .Build();

        var connectionString = config.GetConnectionString("Default")
                               ?? "Server=127.0.0.1;Port=3306;Database=gval_carloc;User=root;Password=;TreatTinyAsBoolean=false;CharSet=utf8mb4;";

        try
        {
            MySqlBootstrap.EnsureDatabaseExists(connectionString);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Impossible de joindre MySQL (WAMP). Vérifiez que MySQL/MariaDB est démarré et la chaîne dans appsettings.json.\n\n"
                + ex.Message,
                "GVAL CarLoc",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
            return;
        }

        var serverVersion = ServerVersion.AutoDetect(connectionString);

        var services = new ServiceCollection();
        services.AddDbContextFactory<AppDbContext>(o =>
            o.UseMySql(connectionString, serverVersion));
        services.AddSingleton<SessionService>();
        services.AddTransient<AuthService>();

        Services = services.BuildServiceProvider();

        using (var db = Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext())
        {
            db.Database.EnsureCreated();
            SqliteSchemaPatches.ApplyClientExtensions(db);
            DbSeeder.Seed(db);
        }

        var main = new MainWindow(Services);
        MainWindow = main;
        main.Show();
    }
}
