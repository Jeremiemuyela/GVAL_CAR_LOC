namespace GVAL.CarLoc.Models;

public class AppUser
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    /// <summary>Connexion suivante : l’utilisateur doit définir un nouvel identifiant / mot de passe.</summary>
    public bool MustChangePassword { get; set; }
}
