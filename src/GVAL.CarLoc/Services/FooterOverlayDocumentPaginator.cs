using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace GVAL.CarLoc.Services;

/// <summary>
/// Superpose le texte du pied de page en bas de chaque page physique (impression / export PDF).
/// Le <see cref="FlowDocument"/> doit avoir une marge basse (<see cref="FlowDocument.PagePadding"/>) suffisante
/// pour que le corps du document n’empiète pas sur la zone du pied.
/// </summary>
internal sealed class FooterOverlayDocumentPaginator : DocumentPaginator
{
    private readonly DocumentPaginator _inner;
    private readonly string _footer;
    private readonly Brush _footerBrush;
    private readonly Pen _separatorPen;

    public FooterOverlayDocumentPaginator(DocumentPaginator inner, string? footerLine)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _footer = string.IsNullOrWhiteSpace(footerLine) ? string.Empty : footerLine.Trim();
        _footerBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
        _footerBrush.Freeze();
        /* Même ton doré que l’ancien séparateur sous le titre du document. */
        _separatorPen = new Pen(new SolidColorBrush(Color.FromRgb(0xC6, 0xA2, 0x4A)), 1);
        _separatorPen.Freeze();
    }

    public override DocumentPage GetPage(int pageNumber)
    {
        var page = _inner.GetPage(pageNumber);
        if (_footer.Length == 0)
            return page;

        var size = page.Size;
        if (size.Width <= 0 || size.Height <= 0)
            return page;

        var pixelsPerDip = GetPixelsPerDip();
        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal,
            FontStretches.Normal);
        const double em = 9.5;
        /* Bloc de texte centré sur la page : mêmes marges que le corps (≈ PagePadding). */
        const double horizontalMargin = 36;
        var blockW = Math.Max(40, size.Width - 2 * horizontalMargin);
        var xBlock = (size.Width - blockW) / 2;

        var ft = new FormattedText(
            _footer,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            em,
            _footerBrush,
            new NumberSubstitution(),
            TextFormattingMode.Display,
            pixelsPerDip)
        {
            MaxTextWidth = blockW,
            TextAlignment = TextAlignment.Center
        };

        const double bottomInset = 18;
        const double sepGap = 6;
        var yText = size.Height - bottomInset - ft.Height;
        var ySep = yText - sepGap;

        /* Ligne dorée : largeur ~ contenu réel + marge, centrée comme le bloc. */
        var contentW = Math.Min(ft.Width, blockW);
        if (contentW < 8)
            contentW = blockW;
        const double lineExtra = 28;
        var lineLen = Math.Min(contentW + lineExtra, blockW);
        lineLen = Math.Max(lineLen, 64);
        var cx = size.Width / 2;
        var xSepStart = cx - lineLen / 2;
        var xSepEnd = cx + lineLen / 2;

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(size));
            var vb = new VisualBrush(page.Visual)
            {
                Stretch = Stretch.Fill,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top
            };
            dc.DrawRectangle(vb, null, new Rect(size));

            dc.DrawLine(_separatorPen, new Point(xSepStart, ySep), new Point(xSepEnd, ySep));

            /* Origine = coin haut-gauche du rectangle de mise en page ; lignes centrées dans [xBlock, xBlock+blockW]. */
            dc.DrawText(ft, new Point(xBlock, yText));
        }

        return new DocumentPage(dv, size, page.BleedBox, page.ContentBox);
    }

    private static double GetPixelsPerDip()
    {
        try
        {
            if (Application.Current?.MainWindow != null)
                return VisualTreeHelper.GetDpi(Application.Current.MainWindow).PixelsPerDip;
        }
        catch
        {
            /* ignore */
        }

        return 1.0;
    }

    public override bool IsPageCountValid => _inner.IsPageCountValid;

    public override int PageCount => _inner.PageCount;

    public override Size PageSize
    {
        get => _inner.PageSize;
        set => _inner.PageSize = value;
    }

    public override IDocumentPaginatorSource? Source => _inner.Source;
}
