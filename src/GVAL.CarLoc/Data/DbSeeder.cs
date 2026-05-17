using System.Security.Cryptography;
using System.Text;
using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Data;

public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        EnsureCompanySettings(db);

        if (db.Users.Any())
            return;

        db.Users.AddRange(
            new AppUser
            {
                Username = "admin",
                DisplayName = "Administrateur",
                Role = UserRole.Admin,
                PasswordHash = HashPassword("admin123"),
                MustChangePassword = true
            },
            new AppUser
            {
                Username = "caissier",
                DisplayName = "Caissier",
                Role = UserRole.Caissier,
                PasswordHash = HashPassword("caissier123"),
                MustChangePassword = true
            });

        db.VehicleCategories.AddRange(
            new VehicleCategory { Name = "Jeep", DailyRateUsd = 200 },
            new VehicleCategory { Name = "Minivan", DailyRateUsd = 100 });

        db.SaveChanges();
    }

    private static void EnsureCompanySettings(AppDbContext db)
    {
        try
        {
            if (db.CompanySettings.Any())
                return;
        }
        catch
        {
            return;
        }

        db.CompanySettings.Add(new CompanySettings
        {
            Id = 1,
            LegalName = "GROUPE VISION D'AIGLE",
            ActivityLine = "LOGISTIQUES",
            LegalForm = "SARL"
        });
        db.SaveChanges();
    }

    public static string HashPassword(string password)
    {
        var salt = "gval_carloc_v1";
        var bytes = Encoding.UTF8.GetBytes(password + salt);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }

    public static bool VerifyPassword(string password, string hashHex)
        => HashPassword(password).Equals(hashHex, StringComparison.OrdinalIgnoreCase);
}
