namespace GVAL.CarLoc.Models;

/// <summary>
/// Profil d’en-tête pour les impressions (une seule ligne Id = 1).
/// </summary>
public class CompanySettings
{
    public int Id { get; set; } = 1;
    public string LegalName { get; set; } = "GROUPE VISION D'AIGLE";
    public string ActivityLine { get; set; } = "LOGISTIQUES";
    public string LegalForm { get; set; } = "SARL";
    public string? AddressLine { get; set; }
    public string? CityLine { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Rccm { get; set; }
    public string? NifTax { get; set; }
    /// <summary>Chemin local du logo (image) pour les impressions.</summary>
    public string? LogoFilePath { get; set; }
    /// <summary>Texte libre rédigé par l’admin, imprimable.</summary>
    public string? AdminPrintableNotes { get; set; }
}
