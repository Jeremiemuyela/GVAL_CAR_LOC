using System.ComponentModel.DataAnnotations.Schema;

namespace GVAL.CarLoc.Models;

public class Vehicle
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public VehicleCategory Category { get; set; } = null!;
    public string BrandModel { get; set; } = string.Empty;
    public string LicensePlate { get; set; } = string.Empty;
    public VehicleStatus Status { get; set; } = VehicleStatus.Active;

    [NotMapped]
    public bool IsStatusActive => Status == VehicleStatus.Active;

    [NotMapped]
    public bool IsStatusDisabled => Status == VehicleStatus.Disabled;

    [NotMapped]
    public bool IsStatusDeleted => Status == VehicleStatus.Deleted;

    [NotMapped]
    public string ActiveStateGlyph => Status switch
    {
        VehicleStatus.Active => "☑",
        VehicleStatus.Disabled => "☐",
        VehicleStatus.Deleted => "✖",
        _ => "☐"
    };

    [NotMapped]
    public string ActiveStateLabel => Status switch
    {
        VehicleStatus.Active => "Actif",
        VehicleStatus.Disabled => "Désactivé",
        VehicleStatus.Deleted => "Supprimé",
        _ => "Désactivé"
    };
}
