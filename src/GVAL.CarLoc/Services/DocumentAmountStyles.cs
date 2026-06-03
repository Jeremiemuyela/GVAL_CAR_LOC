using System.Windows.Media;
using ClosedXML.Excel;

namespace GVAL.CarLoc.Services;

/// <summary>Styles cohérents : encaissement (vert) et net à payer (rouge) uniquement.</summary>
public static class DocumentAmountStyles
{
    public enum RowKind
    {
        Neutral,
        Paid,
        NetDue
    }

    public static RowKind Classify(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
            return RowKind.Neutral;

        var n = label.Trim().ToLowerInvariant();
        if (n.Contains("net à payer", StringComparison.Ordinal) || n.Contains("net a payer", StringComparison.Ordinal))
            return RowKind.NetDue;
        if (n.Contains("montant encaissé", StringComparison.Ordinal) || n.Contains("montant encaisse", StringComparison.Ordinal))
            return RowKind.Paid;
        if (n is "total encaissé" or "total encaisse")
            return RowKind.Paid;
        return RowKind.Neutral;
    }

    public static (Brush LabelForeground, Brush ValueForeground, Brush RowBackground, bool BoldValue) GetWpfStyle(
        RowKind kind, bool legacyHighlight = false)
    {
        return kind switch
        {
            RowKind.Paid => (
                new SolidColorBrush(Color.FromRgb(0x16, 0x65, 0x34)),
                new SolidColorBrush(Color.FromRgb(0x15, 0x80, 0x3D)),
                new SolidColorBrush(Color.FromRgb(0xF0, 0xFD, 0xF4)),
                true),
            RowKind.NetDue => (
                new SolidColorBrush(Color.FromRgb(0x99, 0x1B, 0x1B)),
                new SolidColorBrush(Color.FromRgb(0xB9, 0x1C, 0x1C)),
                new SolidColorBrush(Color.FromRgb(0xFE, 0xF2, 0xF2)),
                true),
            _ when legacyHighlight => (
                new SolidColorBrush(Color.FromRgb(0x0B, 0x1B, 0x33)),
                new SolidColorBrush(Color.FromRgb(0x0B, 0x1B, 0x33)),
                new SolidColorBrush(Color.FromRgb(0xFF, 0xFB, 0xF0)),
                true),
            _ => (
                new SolidColorBrush(Color.FromRgb(0x0B, 0x1B, 0x33)),
                new SolidColorBrush(Color.FromRgb(0x0B, 0x1B, 0x33)),
                Brushes.White,
                false)
        };
    }

    public static (XLColor Foreground, XLColor Background, bool Bold) GetExcelStyle(RowKind kind)
    {
        return kind switch
        {
            RowKind.Paid => (XLColor.FromHtml("#15803D"), XLColor.FromHtml("#F0FDF4"), true),
            RowKind.NetDue => (XLColor.FromHtml("#B91C1C"), XLColor.FromHtml("#FEF2F2"), true),
            _ => (XLColor.FromHtml("#0B1B33"), XLColor.White, false)
        };
    }

    public static void ApplyExcelRow(IXLWorksheet ws, int row, string label)
    {
        var kind = Classify(label);
        if (kind == RowKind.Neutral)
            return;

        var (fg, bg, bold) = GetExcelStyle(kind);
        var range = ws.Range(row, 1, row, 2);
        range.Style.Font.FontColor = fg;
        range.Style.Fill.BackgroundColor = bg;
        if (bold)
            range.Style.Font.Bold = true;
    }
}
