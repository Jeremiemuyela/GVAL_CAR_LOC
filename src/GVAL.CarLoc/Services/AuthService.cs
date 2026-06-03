using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Services;

public class AuthService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    public AuthService(IDbContextFactory<AppDbContext> dbFactory) => _dbFactory = dbFactory;

    public async Task<AppUser?> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == username.Trim(), ct);
        if (user == null) return null;
        return DbSeeder.VerifyPassword(password, user.PasswordHash) ? user : null;
    }

    public async Task<AppUser?> GetUserByIdAsync(int userId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
    }

    public async Task<(bool Ok, string Error)> UpdateAccountAsync(
        int userId,
        string currentPassword,
        string newUsername,
        string? newPassword,
        string displayName,
        CancellationToken ct = default)
    {
        if (!FieldValidators.TryValidateUsername(newUsername, out var username, out var userError))
            return (false, userError);

        displayName = displayName.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
            return (false, "Le nom affiché est obligatoire.");

        if (newPassword != null && !FieldValidators.TryValidatePassword(newPassword, out var pwdError))
            return (false, pwdError);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null)
            return (false, "Utilisateur introuvable.");

        if (!DbSeeder.VerifyPassword(currentPassword, user.PasswordHash))
            return (false, "Mot de passe actuel incorrect.");

        if (!string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase))
        {
            var taken = await db.Users.AnyAsync(
                u => u.Id != userId && u.Username == username, ct);
            if (taken)
                return (false, "Cet identifiant est déjà utilisé.");
            user.Username = username;
        }

        user.DisplayName = displayName;

        if (newPassword != null)
        {
            user.PasswordHash = DbSeeder.HashPassword(newPassword);
            user.MustChangePassword = false;
        }

        await db.SaveChangesAsync(ct);
        return (true, string.Empty);
    }

    public async Task<(bool Ok, string Error, AppUser? User)> CreateUserAsync(
        string username,
        string displayName,
        UserRole role,
        string password,
        CancellationToken ct = default)
    {
        if (!FieldValidators.TryValidateUsername(username, out var normalizedUsername, out var userError))
            return (false, userError, null);

        displayName = displayName.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
            return (false, "Le nom affiché est obligatoire.", null);

        if (!FieldValidators.TryValidatePassword(password, out var pwdError))
            return (false, pwdError, null);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (await db.Users.AnyAsync(u => u.Username == normalizedUsername, ct))
            return (false, "Cet identifiant est déjà utilisé.", null);

        var user = new AppUser
        {
            Username = normalizedUsername,
            DisplayName = displayName,
            Role = role,
            PasswordHash = DbSeeder.HashPassword(password),
            MustChangePassword = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return (true, string.Empty, user);
    }

    public async Task<(bool Ok, string Error)> ResetUserPasswordAsync(
        int targetUserId,
        int adminUserId,
        string newPassword,
        CancellationToken ct = default)
    {
        if (targetUserId == adminUserId)
            return (false, "Vous ne pouvez pas réinitialiser votre propre mot de passe ici. Utilisez « Mon compte ».");

        if (!FieldValidators.TryValidatePassword(newPassword, out var pwdError))
            return (false, pwdError);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == targetUserId, ct);
        if (user == null)
            return (false, "Utilisateur introuvable.");

        user.PasswordHash = DbSeeder.HashPassword(newPassword);
        user.MustChangePassword = true;
        await db.SaveChangesAsync(ct);
        return (true, string.Empty);
    }
}
