using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace GVAL.CarLoc.Services;

/// <summary>Enregistrement direct d’un <see cref="FlowDocument"/> en PDF (sans passer par l’impression).</summary>
public static class FlowDocumentPdfExport
{
    public static void SaveToPdf(FlowDocument doc, string filePath)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        doc.ColumnWidth = double.PositiveInfinity;
        const double a4Width = 8.27 * 96;
        const double a4Height = 11.69 * 96;
        doc.PageWidth = a4Width;
        doc.PageHeight = a4Height;

        var paginator = PrintLayoutService.CreatePrintPaginator(doc);
        paginator.ComputePageCount();
        var pageCount = paginator.PageCount;
        if (pageCount <= 0)
            throw new InvalidOperationException("Le document ne contient aucune page exportable.");

        using var pdf = new PdfDocument();
        pdf.Info.Title = "GVAL CarLoc";

        for (var i = 0; i < pageCount; i++)
        {
            var docPage = paginator.GetPage(i);
            var size = docPage.Size;
            if (size.Width <= 0 || size.Height <= 0)
                continue;

            var visual = docPage.Visual;
            if (visual == null)
                continue;

            var pixelW = Math.Max(1, (int)Math.Ceiling(size.Width));
            var pixelH = Math.Max(1, (int)Math.Ceiling(size.Height));

            var rtb = new RenderTargetBitmap(pixelW, pixelH, 96, 96, PixelFormats.Pbgra32);

            if (visual is UIElement el)
            {
                el.Measure(size);
                el.Arrange(new Rect(size));
                el.UpdateLayout();
            }

            var surface = new DrawingVisual();
            using (var dc = surface.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, size.Width, size.Height));
                var vb = new VisualBrush(visual)
                {
                    Stretch = Stretch.Fill,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top
                };
                dc.DrawRectangle(vb, null, new Rect(0, 0, size.Width, size.Height));
            }

            rtb.Render(surface);
            rtb.Freeze();

            byte[] pngData;
            using (var pngMs = new MemoryStream())
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(rtb));
                encoder.Save(pngMs);
                pngData = pngMs.ToArray();
            }

            using var imgMs = new MemoryStream(pngData, 0, pngData.Length, writable: false, publiclyVisible: true);
            using var xImg = XImage.FromStream(imgMs);

            var pdfPage = pdf.AddPage();
            pdfPage.Width = XUnit.FromPoint(size.Width * 72.0 / 96.0);
            pdfPage.Height = XUnit.FromPoint(size.Height * 72.0 / 96.0);

            using (var gfx = XGraphics.FromPdfPage(pdfPage))
                gfx.DrawImage(xImg, 0, 0, pdfPage.Width.Point, pdfPage.Height.Point);
        }

        if (pdf.PageCount == 0)
            throw new InvalidOperationException("Aucune page n’a pu être générée pour le PDF.");

        pdf.Save(filePath);
    }
}
