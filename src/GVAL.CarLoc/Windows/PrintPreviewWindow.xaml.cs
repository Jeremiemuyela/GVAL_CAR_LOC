using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using GVAL.CarLoc.Services;
using Microsoft.Win32;

namespace GVAL.CarLoc.Windows;

public partial class PrintPreviewWindow : Window
{
    private readonly FlowDocument _document;
    private readonly string _jobName;
    private readonly Func<string, Task>? _exportExcelAsync;

    public PrintPreviewWindow(FlowDocument document, string jobName, Func<string, Task>? exportExcelAsync = null)
    {
        InitializeComponent();
        _document = document;
        _jobName = jobName;
        _exportExcelAsync = exportExcelAsync;
        if (exportExcelAsync != null)
            ExportExcelButton.Visibility = Visibility.Visible;

        _document.ColumnWidth = double.PositiveInfinity;
        DocViewer.Document = _document;
    }

    private FlowDocument? GetDocument() => _document;

    private void SavePdf_Click(object sender, RoutedEventArgs e)
    {
        var doc = GetDocument();
        if (doc == null)
            return;

        var dlg = new SaveFileDialog
        {
            Title = "Enregistrer le PDF",
            Filter = "Fichier PDF (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            FileName = PrintLayoutService.SanitizeFileName(_jobName) + ".pdf",
            AddExtension = true
        };

        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            PrintLayoutService.SaveDocumentToPdf(doc, dlg.FileName);
            MessageBox.Show(
                "Le fichier PDF a été enregistré.",
                "GVAL CarLoc",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "GVAL CarLoc — Enregistrement PDF", MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void ExportExcel_Click(object sender, RoutedEventArgs e)
    {
        if (_exportExcelAsync == null)
            return;

        var dlg = new SaveFileDialog
        {
            Title = "Exporter vers Excel",
            Filter = "Classeur Excel (*.xlsx)|*.xlsx",
            DefaultExt = ".xlsx",
            FileName = PrintLayoutService.SanitizeFileName(_jobName) + ".xlsx",
            AddExtension = true
        };

        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            await _exportExcelAsync(dlg.FileName);
            MessageBox.Show(
                "Le classeur Excel a été enregistré.",
                "GVAL CarLoc",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "GVAL CarLoc — Export Excel", MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var doc = GetDocument();
        if (doc == null)
            return;

        var printDialog = new PrintDialog();
        if (printDialog.ShowDialog() != true)
            return;

        doc.ColumnWidth = double.PositiveInfinity;
        if (printDialog.PrintableAreaWidth > 0 && printDialog.PrintableAreaHeight > 0)
        {
            doc.PageWidth = printDialog.PrintableAreaWidth;
            doc.PageHeight = printDialog.PrintableAreaHeight;
        }

        var paginator = PrintLayoutService.CreatePrintPaginator(doc);
        paginator.ComputePageCount();
        printDialog.PrintDocument(paginator, _jobName);
        DialogResult = true;
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
