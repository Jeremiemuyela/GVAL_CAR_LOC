using System.ComponentModel.DataAnnotations.Schema;

namespace GVAL.CarLoc.Models;

public class Client
{
    public int Id { get; set; }
    public ClientKind Kind { get; set; } = ClientKind.Individu;
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? IdDocument { get; set; }
    /// <summary>Chemins locaux des scans (recto / verso), copiés sous Documents\Clients\{Id}\.</summary>
    public string? IdPhotoRectoPath { get; set; }
    public string? IdPhotoVersoPath { get; set; }
    public string? RccmNumber { get; set; }
    public DateTime CreatedAt { get; set; }

    [NotMapped]
    public string TypeLibelle => Kind == ClientKind.Entreprise ? "Entreprise" : "Individu";

    [NotMapped]
    public string? IdentiteOuRccm => Kind == ClientKind.Entreprise ? RccmNumber : IdDocument;
}
