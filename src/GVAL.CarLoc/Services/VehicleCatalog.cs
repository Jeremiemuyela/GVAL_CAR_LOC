namespace GVAL.CarLoc.Services;

public static class VehicleCatalog
{
    public const string Jeep = "Jeep";
    public const string Minivan = "Minivan";

    public static IReadOnlyDictionary<string, string[]> ModelsByCategory { get; } =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [Jeep] = new[] { "Toyota TX", "Toyota Fortuner" },
            [Minivan] = new[] { "Toyota Alphard", "Nissan Qashqai" }
        };

    public static IEnumerable<string> ModelsFor(string categoryName) =>
        ModelsByCategory.TryGetValue(categoryName, out var m) ? m : Array.Empty<string>();
}
