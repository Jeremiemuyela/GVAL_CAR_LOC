using System.IO;

namespace GVAL.CarLoc.Services;

public static class CompanyBrandingStorage
{
    private static string BrandingDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GVAL_CarLoc",
        "Branding");

    public static string CopyLogoFromFile(string sourcePath)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException();

        Directory.CreateDirectory(BrandingDir);
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (ext is not ".png" and not ".jpg" and not ".jpeg")
            throw new InvalidOperationException("Logo : utilisez PNG ou JPG.");

        var dest = Path.Combine(BrandingDir, "company_logo" + ext);
        File.Copy(sourcePath, dest, true);
        return dest;
    }
}
