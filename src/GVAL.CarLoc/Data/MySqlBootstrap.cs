using MySqlConnector;

namespace GVAL.CarLoc.Data;

/// <summary>
/// Crée la base MySQL/MariaDB si elle n’existe pas (WAMP : serveur démarré, compte root, etc.).
/// </summary>
public static class MySqlBootstrap
{
    public static void EnsureDatabaseExists(string connectionString)
    {
        var builder = new MySqlConnectionStringBuilder(connectionString);
        var database = builder.Database;
        if (string.IsNullOrWhiteSpace(database))
            return;

        builder.Database = "";
        using var conn = new MySqlConnection(builder.ConnectionString);
        conn.Open();
        var safeName = database.Replace("`", "``", StringComparison.Ordinal);
        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            $"CREATE DATABASE IF NOT EXISTS `{safeName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
        cmd.ExecuteNonQuery();
    }
}
