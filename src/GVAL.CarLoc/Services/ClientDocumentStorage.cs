using System.IO;

namespace GVAL.CarLoc.Services;

/// <summary>
/// Copie des photos de pièce d’identité sous %LocalAppData%\GVAL_CarLoc\Documents\...
/// </summary>
public static class ClientDocumentStorage
{
    private static string AppDocsRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GVAL_CarLoc",
        "Documents");

    public static string GetPendingFolder(Guid session) =>
        Path.Combine(AppDocsRoot, "Pending", session.ToString("N"));

    public static string GetClientFolder(int clientId) =>
        Path.Combine(AppDocsRoot, "Clients", clientId.ToString("D"));

    public static bool IsAllowedImage(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext == ".jpg" || ext == ".jpeg" || ext == ".png";
    }

    public static string CopyToPending(Guid session, string side, string sourcePath)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException();
        if (!IsAllowedImage(sourcePath))
            throw new InvalidOperationException("Formats acceptés : JPG, JPEG, PNG.");

        var dir = GetPendingFolder(session);
        Directory.CreateDirectory(dir);
        var ext = Path.GetExtension(sourcePath);
        var dest = Path.Combine(dir, side + ext);
        File.Copy(sourcePath, dest, true);
        return dest;
    }

    /// <summary>
    /// Après création du client : déplace pending vers le dossier client et retourne les chemins finaux.
    /// </summary>
    public static (string? recto, string? verso) CommitPendingToClient(int clientId, Guid session,
        string? existingRecto, string? existingVerso)
    {
        var folder = GetClientFolder(clientId);
        Directory.CreateDirectory(folder);

        var recto = existingRecto;
        var verso = existingVerso;
        var pending = GetPendingFolder(session);

        if (!Directory.Exists(pending))
            return (recto, verso);

        foreach (var file in Directory.EnumerateFiles(pending))
        {
            var baseName = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
            var ext = Path.GetExtension(file);
            if (baseName == "recto")
            {
                var dest = Path.Combine(folder, "id_recto" + ext);
                File.Copy(file, dest, true);
                recto = dest;
            }
            else if (baseName == "verso")
            {
                var dest = Path.Combine(folder, "id_verso" + ext);
                File.Copy(file, dest, true);
                verso = dest;
            }
        }

        try
        {
            Directory.Delete(pending, true);
        }
        catch
        {
            /* ignore */
        }

        return (recto, verso);
    }

    /// <summary>
    /// Client existant : copie directe dans son dossier (écrase id_recto / id_verso même extension).
    /// </summary>
    public static string CopyDirectToClient(int clientId, string side, string sourcePath)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException();
        if (!IsAllowedImage(sourcePath))
            throw new InvalidOperationException("Formats acceptés : JPG, JPEG, PNG.");

        var folder = GetClientFolder(clientId);
        Directory.CreateDirectory(folder);
        var ext = Path.GetExtension(sourcePath);
        var name = side.Equals("verso", StringComparison.OrdinalIgnoreCase) ? "id_verso" : "id_recto";
        var dest = Path.Combine(folder, name + ext);
        File.Copy(sourcePath, dest, true);
        return dest;
    }
}
