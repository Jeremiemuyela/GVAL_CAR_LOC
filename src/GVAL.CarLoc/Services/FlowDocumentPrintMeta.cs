using System.Windows;
using System.Windows.Documents;

namespace GVAL.CarLoc.Services;

/// <summary>Données pour la composition à l’impression / PDF (pied de page en bas de page).</summary>
public static class FlowDocumentPrintMeta
{
    public static readonly DependencyProperty PageFooterLineProperty = DependencyProperty.RegisterAttached(
        "PageFooterLine",
        typeof(string),
        typeof(FlowDocumentPrintMeta),
        new FrameworkPropertyMetadata(null));

    public static string? GetPageFooterLine(FlowDocument d) => (string?)d.GetValue(PageFooterLineProperty);

    public static void SetPageFooterLine(FlowDocument d, string? value) => d.SetValue(PageFooterLineProperty, value);
}
