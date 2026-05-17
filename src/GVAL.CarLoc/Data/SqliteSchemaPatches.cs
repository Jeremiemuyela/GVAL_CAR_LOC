using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Data;

/// <summary>
/// Bases SQLite déjà créées avec <see cref="DatabaseFacade.EnsureCreated"/> : ajout des colonnes manquantes.
/// </summary>
public static class SqliteSchemaPatches
{
    private static bool IsSqlite(DbContext db) =>
        string.Equals(db.Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite",
            StringComparison.Ordinal);
    private static bool IsMySql(DbContext db) =>
        string.Equals(db.Database.ProviderName, "Pomelo.EntityFrameworkCore.MySql",
            StringComparison.Ordinal);

    public static void ApplyClientExtensions(AppDbContext db)
    {
        if (!IsSqlite(db) && !IsMySql(db))
            return;

        TryAlter(db, "ALTER TABLE Clients ADD COLUMN Kind INTEGER NOT NULL DEFAULT 0");
        TryAlter(db, "ALTER TABLE Clients ADD COLUMN RccmNumber TEXT NULL");
        TryAlter(db, "ALTER TABLE Clients ADD COLUMN IdPhotoRectoPath TEXT NULL");
        TryAlter(db, "ALTER TABLE Clients ADD COLUMN IdPhotoVersoPath TEXT NULL");
        if (IsSqlite(db))
            EnsureCompanySettingsTable(db);

        ApplyLegacyRentalInvoiceColumns(db);
        ApplyInvoiceKindAndMultiplicity(db);
        ApplyInvoiceManualOverrideColumn(db);
        ApplyVehicleStatusState(db);
        EnsureDebtsTable(db);
        ApplyUserMustChangePassword(db);
        RecalculateExistingInvoiceAmounts(db);
    }

    private static void ApplyUserMustChangePassword(AppDbContext db)
    {
        if (IsSqlite(db))
            TryAlter(db, "ALTER TABLE Users ADD COLUMN MustChangePassword INTEGER NOT NULL DEFAULT 0");
        if (IsMySql(db))
            TryAlter(db, "ALTER TABLE Users ADD COLUMN MustChangePassword TINYINT(1) NOT NULL DEFAULT 0");

        try
        {
            var users = db.Users.ToList();
            var changed = false;
            foreach (var u in users)
            {
                if (u.MustChangePassword)
                    continue;
                if (DbSeeder.VerifyPassword("admin123", u.PasswordHash) ||
                    DbSeeder.VerifyPassword("caissier123", u.PasswordHash))
                {
                    u.MustChangePassword = true;
                    changed = true;
                }
            }

            if (changed)
                db.SaveChanges();
        }
        catch
        {
            // ignore si colonne pas encore disponible
        }
    }

    /// <summary>
    /// <see cref="DatabaseFacade.EnsureCreated"/> ne modifie pas une BDD déjà créée :
    /// ces colonnes peuvent manquer si le modèle a évolué après la première ouverture.
    /// </summary>
    private static void ApplyLegacyRentalInvoiceColumns(AppDbContext db)
    {
        if (!IsSqlite(db) && !IsMySql(db))
            return;

        // Utilisateur par défaut = 1 (admin démo) pour les lignes déjà présentes, le cas échéant.
        TryAlter(db, "ALTER TABLE Rentals ADD COLUMN CreatedByUserId INTEGER NOT NULL DEFAULT 1");
        TryAlter(db, "ALTER TABLE Invoices ADD COLUMN IssuedByUserId INTEGER NOT NULL DEFAULT 1");
    }

    private static void ApplyInvoiceManualOverrideColumn(AppDbContext db)
    {
        if (IsSqlite(db))
            TryAlter(db, "ALTER TABLE Invoices ADD COLUMN ManualOverride INTEGER NOT NULL DEFAULT 0");
        if (IsMySql(db))
            TryAlter(db, "ALTER TABLE Invoices ADD COLUMN ManualOverride TINYINT(1) NOT NULL DEFAULT 0");
    }

    private static void ApplyInvoiceKindAndMultiplicity(AppDbContext db)
    {
        if (IsSqlite(db))
        {
            TryAlter(db, "ALTER TABLE Invoices ADD COLUMN Kind INTEGER NOT NULL DEFAULT 1");
            TrySql(db, "DROP INDEX IF EXISTS IX_Invoices_RentalId");
            TrySql(db, "CREATE INDEX IF NOT EXISTS IX_Invoices_RentalId ON Invoices(RentalId)");
            return;
        }

        if (IsMySql(db))
        {
            TryAlter(db, "ALTER TABLE Invoices ADD COLUMN Kind INT NOT NULL DEFAULT 1");
            TrySql(db, "ALTER TABLE Invoices DROP INDEX IX_Invoices_RentalId");
            TrySql(db, "CREATE INDEX IX_Invoices_RentalId ON Invoices (RentalId)");
        }
    }

    private static void ApplyVehicleStatusState(AppDbContext db)
    {
        if (!IsSqlite(db) && !IsMySql(db))
            return;

        if (IsSqlite(db))
        {
            TryAlter(db, "ALTER TABLE Vehicles ADD COLUMN Status INTEGER NOT NULL DEFAULT 0");
            TrySql(db, "UPDATE Vehicles SET Status = CASE WHEN IFNULL(IsDeleted, 0) = 1 THEN 2 WHEN IFNULL(IsActive, 1) = 1 THEN 0 ELSE 1 END");
        }
        else
        {
            TryAlter(db, "ALTER TABLE Vehicles ADD COLUMN Status INT NOT NULL DEFAULT 0");
            TrySql(db, "UPDATE Vehicles SET Status = CASE WHEN IFNULL(IsDeleted, 0) = 1 THEN 2 WHEN IFNULL(IsActive, 1) = 1 THEN 0 ELSE 1 END");
        }
    }

    private static void RecalculateExistingInvoiceAmounts(AppDbContext db)
    {
        if (!IsSqlite(db) && !IsMySql(db))
            return;

        var invoices = db.Invoices
            .Include(i => i.Rental)
            .OrderBy(i => i.RentalId)
            .ThenBy(i => i.IssuedAt)
            .ThenBy(i => i.Id)
            .ToList();

        if (invoices.Count == 0)
            return;

        var changed = false;

        foreach (var byRental in invoices.GroupBy(i => i.RentalId))
        {
            var first = byRental.FirstOrDefault();
            var rental = first?.Rental;
            if (rental == null)
                continue;

            var plannedDays = Math.Max(1, (rental.PlannedEndDate.Date - rental.StartDate.Date).Days + 1);
            var baseAmount = plannedDays * rental.DailyRateUsd;
            decimal acompteBefore = 0m;

            foreach (var inv in byRental.OrderBy(i => i.IssuedAt).ThenBy(i => i.Id))
            {
                if (inv.Kind == Models.InvoiceKind.ReglementDette)
                    continue;

                if (inv.ManualOverride)
                {
                    if (inv.Kind == Models.InvoiceKind.Acompte)
                        acompteBefore += inv.TotalAmountUsd;
                    continue;
                }

                DateTime penaltyRefEnd;
                if (inv.Kind == Models.InvoiceKind.Acompte)
                    penaltyRefEnd = RentalBilling.AdvanceInvoicePenaltyReferenceEnd(
                        rental.PlannedEndDate, inv.IssuedAt, rental.ActualEndDate);
                else
                    penaltyRefEnd = rental.ActualEndDate ?? rental.PlannedEndDate;

                var extraDays = RentalBilling.LateExtraDays(rental.PlannedEndDate, penaltyRefEnd);
                var penalty = extraDays * rental.DailyRateUsd;
                var totalGlobal = baseAmount + penalty;
                var total = inv.Kind == Models.InvoiceKind.Acompte
                    ? inv.TotalAmountUsd
                    : Math.Max(0m, totalGlobal - acompteBefore);

                if (inv.PlannedDays != plannedDays)
                {
                    inv.PlannedDays = plannedDays;
                    changed = true;
                }

                if (inv.ExtraDays != extraDays)
                {
                    inv.ExtraDays = extraDays;
                    changed = true;
                }

                if (inv.BaseAmountUsd != baseAmount)
                {
                    inv.BaseAmountUsd = baseAmount;
                    changed = true;
                }

                if (inv.PenaltyAmountUsd != penalty)
                {
                    inv.PenaltyAmountUsd = penalty;
                    changed = true;
                }

                if (inv.TotalAmountUsd != total)
                {
                    inv.TotalAmountUsd = total;
                    changed = true;
                }

                if (inv.Kind == Models.InvoiceKind.Acompte)
                    acompteBefore += inv.TotalAmountUsd;
            }
        }

        if (changed)
            db.SaveChanges();
    }

    private static void EnsureDebtsTable(AppDbContext db)
    {
        if (!IsSqlite(db) && !IsMySql(db))
            return;

        if (IsSqlite(db))
        {
            TrySql(db,
                """
                CREATE TABLE IF NOT EXISTS Debts (
                    Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                    RentalId INTEGER NOT NULL,
                    FinalInvoiceId INTEGER NOT NULL,
                    InitialAmountUsd REAL NOT NULL,
                    BalanceUsd REAL NOT NULL,
                    OpenedAt TEXT NOT NULL,
                    SettledAt TEXT NULL
                );
                """);
            TrySql(db, "CREATE INDEX IF NOT EXISTS IX_Debts_RentalId ON Debts(RentalId)");
            return;
        }

        TrySql(db,
            """
            CREATE TABLE IF NOT EXISTS Debts (
                Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                RentalId INT NOT NULL,
                FinalInvoiceId INT NOT NULL,
                InitialAmountUsd DECIMAL(18,2) NOT NULL,
                BalanceUsd DECIMAL(18,2) NOT NULL,
                OpenedAt DATETIME(6) NOT NULL,
                SettledAt DATETIME(6) NULL,
                INDEX IX_Debts_RentalId (RentalId)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
            """);
    }

    private static void EnsureCompanySettingsTable(AppDbContext db)
    {
        if (!IsSqlite(db))
            return;

        try
        {
            db.Database.ExecuteSqlRaw(
                """
                CREATE TABLE IF NOT EXISTS CompanySettings (
                    Id INTEGER NOT NULL PRIMARY KEY,
                    LegalName TEXT NOT NULL DEFAULT '',
                    ActivityLine TEXT NOT NULL DEFAULT '',
                    LegalForm TEXT NOT NULL DEFAULT '',
                    AddressLine TEXT NULL,
                    CityLine TEXT NULL,
                    Phone TEXT NULL,
                    Email TEXT NULL,
                    Rccm TEXT NULL,
                    NifTax TEXT NULL,
                    LogoFilePath TEXT NULL,
                    AdminPrintableNotes TEXT NULL
                );
                """);
            db.Database.ExecuteSqlRaw(
                """
                INSERT OR IGNORE INTO CompanySettings (Id, LegalName, ActivityLine, LegalForm)
                VALUES (1, 'GROUPE VISION D''AIGLE', 'LOGISTIQUES', 'SARL');
                """);
        }
        catch
        {
            /* ignore */
        }
    }

    private static void TryAlter(AppDbContext db, string sql)
    {
        try
        {
            db.Database.ExecuteSqlRaw(sql);
        }
        catch
        {
            /* colonne déjà présente ou table absente */
        }
    }

    private static void TrySql(AppDbContext db, string sql)
    {
        try
        {
            db.Database.ExecuteSqlRaw(sql);
        }
        catch
        {
            /* ignore */
        }
    }
}
