using System.Windows;

namespace GVAL.CarLoc;

/// <summary>
/// Évite de mettre à jour l’UI après navigation si la vue a déjà été déchargée (sinon exception et fermeture de l’app).
/// </summary>
internal static class ViewAsync
{
    public static bool StillHere(FrameworkElement view) => view is { IsLoaded: true };
}
