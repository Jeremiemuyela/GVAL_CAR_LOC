using System.Text.RegularExpressions;

namespace GVAL.CarLoc.Services;

/// <summary>Contraintes de saisie communes (clients, société, comptes).</summary>
public static class FieldValidators
{
    public const string PhoneHint = "Téléphone : indicatif +243 puis 9 chiffres (ex. +243812345678).";
    public const string EmailHint = "E-mail : doit contenir @ et se terminer par .com (ex. contact@exemple.com).";
    public const string EmailOptionalHint = "Laisser vide ou " + EmailHint;
    public const string PasswordHint = "Mot de passe : au moins 6 caractères.";
    public const string UsernameHint = "Identifiant : 3 à 32 caractères (lettres, chiffres, . _ -).";

    private static readonly Regex EmailRegex =
        new(@"^[^\s@]+@[^\s@]+\.com$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex PhoneRegex =
        new(@"^\+243\d{9}$", RegexOptions.CultureInvariant);

    private static readonly Regex UsernameRegex =
        new(@"^[a-zA-Z0-9._-]{3,32}$", RegexOptions.CultureInvariant);

    public static bool TryValidateEmail(string? email, bool required, out string? normalized, out string error)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(email))
        {
            if (required)
            {
                error = "L’e-mail est obligatoire. " + EmailHint;
                return false;
            }

            error = string.Empty;
            return true;
        }

        var trimmed = email.Trim();
        if (!EmailRegex.IsMatch(trimmed))
        {
            error = EmailHint;
            return false;
        }

        normalized = trimmed;
        error = string.Empty;
        return true;
    }

    public static bool TryValidatePhone(string? phone, out string normalized, out string error)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(phone))
        {
            error = "Le téléphone est obligatoire. " + PhoneHint;
            return false;
        }

        var compact = Regex.Replace(phone.Trim(), @"[\s\-\.()]", "");
        if (compact.StartsWith("00243", StringComparison.Ordinal))
            compact = "+243" + compact[5..];
        else if (compact.StartsWith("243", StringComparison.Ordinal) && compact.Length == 12)
            compact = "+" + compact;
        else if (compact.StartsWith('0') && compact.Length == 10)
            compact = "+243" + compact[1..];

        if (!PhoneRegex.IsMatch(compact))
        {
            error = PhoneHint;
            return false;
        }

        normalized = compact;
        error = string.Empty;
        return true;
    }

    public static bool TryValidateUsername(string? username, out string normalized, out string error)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(username))
        {
            error = "L’identifiant est obligatoire. " + UsernameHint;
            return false;
        }

        normalized = username.Trim();
        if (!UsernameRegex.IsMatch(normalized))
        {
            error = UsernameHint;
            return false;
        }

        error = string.Empty;
        return true;
    }

    public static bool TryValidatePassword(string? password, out string error)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
        {
            error = PasswordHint;
            return false;
        }

        error = string.Empty;
        return true;
    }
}
