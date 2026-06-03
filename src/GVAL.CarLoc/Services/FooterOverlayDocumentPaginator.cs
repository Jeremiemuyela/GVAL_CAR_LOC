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

    private readonly string[] _footerLines;

    private readonly Brush _footerBrush;

    private readonly Pen _separatorPen;



    public FooterOverlayDocumentPaginator(DocumentPaginator inner, string? footerLine)

    {

        _inner = inner ?? throw new ArgumentNullException(nameof(inner));

        _footerLines = string.IsNullOrWhiteSpace(footerLine)

            ? []

            : footerLine.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();

        _footerBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));

        _footerBrush.Freeze();

        _separatorPen = new Pen(new SolidColorBrush(Color.FromRgb(0xC6, 0xA2, 0x4A)), 1);

        _separatorPen.Freeze();

    }



    public override DocumentPage GetPage(int pageNumber)

    {

        var page = _inner.GetPage(pageNumber);

        if (_footerLines.Length == 0)

            return page;



        var size = page.Size;

        if (size.Width <= 0 || size.Height <= 0)

            return page;



        var pixelsPerDip = GetPixelsPerDip();

        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal,

            FontStretches.Normal);

        const double em = 9.5;

        const double horizontalMargin = 36;

        var blockW = Math.Max(40, size.Width - 2 * horizontalMargin);

        var xBlock = (size.Width - blockW) / 2;



        var formattedLines = new List<FormattedText>(_footerLines.Length);

        foreach (var line in _footerLines)

        {

            var ft = new FormattedText(

                line,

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

            formattedLines.Add(ft);

        }



        const double bottomInset = 18;

        const double sepGap = 6;

        const double lineGap = 3;

        var totalTextHeight = formattedLines.Sum(ft => ft.Height) + lineGap * Math.Max(0, formattedLines.Count - 1);

        var yText = size.Height - bottomInset - totalTextHeight;

        var ySep = yText - sepGap;



        var contentW = formattedLines.Count > 0

            ? Math.Min(formattedLines.Max(ft => ft.Width), blockW)

            : blockW;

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



            var y = yText;

            foreach (var ft in formattedLines)

            {

                dc.DrawText(ft, new Point(xBlock, y));

                y += ft.Height + lineGap;

            }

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

