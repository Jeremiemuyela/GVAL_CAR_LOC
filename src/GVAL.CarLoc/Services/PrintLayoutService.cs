using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GVAL.CarLoc.Models;
using GVAL.CarLoc.Windows;

namespace GVAL.CarLoc.Services;

public static class PrintLayoutService
{
    private static readonly SolidColorBrush TableBorder = new(Color.FromRgb(0xE2, 0xE8, 0xF0));
    private static readonly SolidColorBrush TableHeaderBg = new(Color.FromRgb(0xF1, 0xF5, 0xF9));
    private static readonly SolidColorBrush TableGroupBg = new(Color.FromRgb(0xE8, 0xEE, 0xF8));
    private static readonly SolidColorBrush PrimaryText = new(Color.FromRgb(0x13, 0x24, 0x47));

    public static (FlowDocument Document, Section MainSection) CreateShell(CompanySettings company, string documentTitle,
        string? subtitle = null)
    {
        var doc = new FlowDocument
        {
            PagePadding = new Thickness(48, 40, 48, 48),
            ColumnWidth = double.PositiveInfinity,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11,
            Background = Brushes.White,
            Foreground = new SolidColorBrush(Color.FromRgb(0x0B, 0x1B, 0x33))
        };

        var main = new Section();
        AddHeaderLogoLeft(main, company);

        main.Blocks.Add(new Paragraph(new Run(documentTitle))
        {
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            Foreground = PrimaryText,
            Margin = new Thickness(0, 8, 0, 4),
            TextAlignment = TextAlignment.Center
        });

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            main.Blocks.Add(new Paragraph(new Run(subtitle))
            {
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 0, 0, 10),
                TextAlignment = TextAlignment.Center
            });
        }

        main.Blocks.Add(new Paragraph(new Run(new string('─', 52)))
        {
            Foreground = new SolidColorBrush(Color.FromRgb(0xC6, 0xA2, 0x4A)),
            Margin = new Thickness(0, 0, 0, 14),
            TextAlignment = TextAlignment.Center
        });

        doc.Blocks.Add(main);
        return (doc, main);
    }

    public static FlowDocument BuildInvoiceDocument(
        CompanySettings company,
        Invoice inv,
        decimal acompteSumForRental = 0m,
        decimal acompteBeforeCurrent = 0m,
        DebtSettlementPrintInfo? debtSettlementInfo = null)
    {
        if (inv.Kind == InvoiceKind.ReglementDette)
            return BuildDebtSettlementDocument(company, inv, debtSettlementInfo);

        var docTitle = inv.Kind == InvoiceKind.Acompte ? "FACTURE D'ACOMPTE" : "FACTURE FINALE DE LOCATION";
        var (doc, main) = CreateShell(company, docTitle,
            $"Réf. n° {inv.Id} — Émise le {inv.IssuedAt:dd/MM/yyyy à HH:mm}");

        var r = inv.Rental;
        var cl = r.Client;
        var v = r.Vehicle;
        var cat = v.Category;

        AddKeyValueTable(main, 1, "Locataire",
        [
            ("Nom / raison sociale", cl.FullName),
            ("Type", cl.TypeLibelle),
            ("Téléphone", cl.Phone),
            ("E-mail", cl.Email ?? "—"),
            (cl.Kind == ClientKind.Entreprise ? "RCCM (client)" : "Pièce d’identité (réf.)",
                cl.Kind == ClientKind.Entreprise
                    ? (cl.RccmNumber ?? "—")
                    : (cl.IdDocument ?? "—"))
        ]);

        AddKeyValueTable(main, 2, "Véhicule",
        [
            ("Modèle", v.BrandModel),
            ("Immatriculation", v.LicensePlate),
            ("Catégorie", cat?.Name ?? "—"),
            ("Tarif journalier (contrat)", $"{r.DailyRateUsd:N2} $")
        ]);

        var periodRows = new List<(string Label, string Value)>
        {
            ("Date de début", r.StartDate.ToString("dd/MM/yyyy")),
            ("Fin prévue", r.PlannedEndDate.ToString("dd/MM/yyyy"))
        };
        if (inv.Kind != InvoiceKind.Acompte)
            periodRows.Add(("Retour effectif",
                r.ActualEndDate.HasValue ? r.ActualEndDate.Value.ToString("dd/MM/yyyy") : "—"));
        AddKeyValueTable(main, 3, "Période", periodRows);

        var globalToDate = inv.BaseAmountUsd + inv.PenaltyAmountUsd;
        var amountRows = new List<(string, string)>
        {
            ("Jours prévus", inv.PlannedDays.ToString()),
            ("Jours supplémentaires", inv.ExtraDays.ToString()),
            ("Montant de base (location prévue)", $"{inv.BaseAmountUsd:N2} $"),
            ("Pénalité de retard", $"{inv.PenaltyAmountUsd:N2} $"),
            ("Total global (base + pénalité)", $"{globalToDate:N2} $")
        };
        if (inv.Kind == InvoiceKind.Acompte)
        {
            var netToPay = Math.Max(0m, globalToDate - (acompteBeforeCurrent + inv.TotalAmountUsd));
            amountRows.Add(("Acomptes déjà versés (avant cette facture)", $"{acompteBeforeCurrent:N2} $"));
            amountRows.Add(("Montant encaissé (cette facture)", $"{inv.TotalAmountUsd:N2} $"));
            amountRows.Add(("Net à payer (reste)", $"{netToPay:N2} $"));
        }
        else
        {
            amountRows.Add(("Acomptes (cette location)", $"{acompteSumForRental:N2} $"));
            amountRows.Add(("Net à payer (cette facture)", $"{inv.TotalAmountUsd:N2} $"));
        }
        AddKeyValueTable(main, 4, "Montants (USD)", amountRows, emphasizeLastRow: true);

        if (!string.IsNullOrWhiteSpace(inv.Notes))
            AddKeyValueTable(main, 5, "Remarques", [("Note", inv.Notes)]);

        RegisterPrintPageFooter(doc, company);
        return doc;
    }

    public static FlowDocument BuildDebtSettlementDocument(CompanySettings company, Invoice inv,
        DebtSettlementPrintInfo? info = null)
    {
        var (doc, main) = CreateShell(company, "REÇU — RÈGLEMENT DE DETTE",
            $"Réf. n° {inv.Id} — Émis le {inv.IssuedAt:dd/MM/yyyy à HH:mm}");

        var r = inv.Rental;
        var cl = r.Client;
        var v = r.Vehicle;
        var cat = v.Category;

        AddKeyValueTable(main, 1, "Locataire",
        [
            ("Nom / raison sociale", cl.FullName),
            ("Type", cl.TypeLibelle),
            ("Téléphone", cl.Phone),
            ("E-mail", cl.Email ?? "—")
        ]);

        AddKeyValueTable(main, 2, "Référence location",
        [
            ("N° location", r.Id.ToString()),
            ("Véhicule", $"{v.BrandModel} — {v.LicensePlate}"),
            ("Catégorie", cat?.Name ?? "—"),
            ("Période (début — fin prévue)",
                $"{r.StartDate:dd/MM/yyyy} — {r.PlannedEndDate:dd/MM/yyyy}"),
            ("Tarif journalier (contrat)", $"{r.DailyRateUsd:N2} $"),
            ("Retour effectif",
                r.ActualEndDate.HasValue ? r.ActualEndDate.Value.ToString("dd/MM/yyyy") : "—")
        ]);

        if (info != null)
        {
            AddKeyValueTable(main, 3, "Origine de la dette (facture finale)",
            [
                ("Facture finale n°", info.FinalInvoiceId.ToString()),
                ("Émise le", info.FinalInvoiceIssuedAt.ToString("dd/MM/yyyy HH:mm")),
                ("Jours prévus / supplémentaires",
                    $"{info.FinalPlannedDays} / {info.FinalExtraDays}"),
                ("Montant de base (USD)", $"{info.FinalBaseUsd:N2} $"),
                ("Pénalité de retard (USD)", $"{info.FinalPenaltyUsd:N2} $"),
                ("Total contractuel base + pénalité (USD)", $"{info.FinalContractTotalUsd:N2} $"),
                ("Acomptes encaissés avant clôture (USD)", $"{info.AcomptesAvantClotureUsd:N2} $"),
                ("Net facturé à la clôture — créance (USD)", $"{info.FinalNetOnInvoiceUsd:N2} $"),
                ("Dette initiale enregistrée (USD)", $"{info.DetteInitialeUsd:N2} $"),
                ("Ouverture de la dette le", info.DetteOuverteLe.ToString("dd/MM/yyyy HH:mm"))
            ]);

            AddKeyValueTable(main, 4, "Situation de ce règlement (USD)",
            [
                ("Cumul règlements dette avant ce document", $"{info.ReglementsAnterieursCumulUsd:N2} $"),
                ("Solde dû avant ce paiement", $"{info.SoldeDuAvantCePaiementUsd:N2} $"),
                ("Montant encaissé sur ce document", $"{info.MontantEncaisseSurCeDocumentUsd:N2} $"),
                ("Net à payer ultérieurement (reste dû)", $"{info.NetAPayerUlterieurementUsd:N2} $")
            ], emphasizeLastRow: true);
        }
        else
        {
            AddKeyValueTable(main, 3, "Paiement (USD)",
            [
                ("Montant encaissé (règlement dette)", $"{inv.TotalAmountUsd:N2} $")
            ], emphasizeLastRow: true);
        }

        if (!string.IsNullOrWhiteSpace(inv.Notes))
            AddKeyValueTable(main, info != null ? 5 : 4, "Détail textuel (historique)",
                [("Note", inv.Notes)]);

        RegisterPrintPageFooter(doc, company);
        return doc;
    }

    public static FlowDocument BuildReportDocument(CompanySettings company, ActivityReportSummary s,
        string? subtitle = null, bool cashierScopeOnly = false)
    {
        var title = cashierScopeOnly ? "MA CAISSE" : "RAPPORT D’ACTIVITÉ";
        var (doc, main) = CreateShell(company, title,
            subtitle ?? $"Généré le {DateTime.Now:dd/MM/yyyy à HH:mm}");

        AddKeyValueTable(main, 1, "Trésorerie",
        [
            ("Factures émises", s.InvoiceCount.ToString()),
            ("Acomptes", $"{s.AcomptesEncaissesUsd:N2} $"),
            ("Règlements dette", $"{s.ReglementsDetteEncaissesUsd:N2} $"),
            ("Total encaissé", $"{s.TotalEncaisseUsd:N2} $")
        ]);

        if (cashierScopeOnly)
        {
            RegisterPrintPageFooter(doc, company);
            return doc;
        }

        AddKeyValueTable(main, 2, "Attendu et dettes",
        [
            ("Total attendu", $"{s.VolumeFacturesUsd:N2} $"),
            ("Dont acomptes", $"{s.AcomptesEncaissesUsd:N2} $"),
            ("Dont dettes ouvertes", $"{s.NouvellesDettesInitialUsd:N2} $"),
            ("Encours", $"{s.EncoursDettesUsd:N2} $")
        ]);

        AddKeyValueTable(main, 3, "Clôture",
        [
            ("Net finales", $"{s.FinalesNetFactureUsd:N2} $"),
            ("Part base net", $"{s.FinalesNetPartBaseUsd:N2} $"),
            ("Part pénalité net", $"{s.FinalesNetPartPenaliteUsd:N2} $"),
            ("Bases brutes (finales)", $"{s.BasesBrutesFinalesUsd:N2} $"),
            ("Pénalités brutes (finales)", $"{s.PenalitesBrutesFinalesUsd:N2} $"),
            ("Créance base", $"{s.CreanceBaseUsd:N2} $"),
            ("Créance pénalité", $"{s.CreancePenaliteUsd:N2} $"),
            ("Règl. période → base (clôtures période)", $"{s.ReglementsDetteSurBaseUsd:N2} $"),
            ("Règl. période → pénalité (clôtures période)", $"{s.ReglementsDetteSurPenaliteUsd:N2} $"),
            ("Règl. période (autres clôtures)", $"{s.ReglementsDetteHorsCloturesPeriodeUsd:N2} $")
        ]);

        AddKeyValueTable(main, 4, "Activité",
        [
            ("Locations clôturées", s.CompletedRentals.ToString()),
            ("Finales avec retard", s.FinalesAvecRetardCount.ToString())
        ]);

        RegisterPrintPageFooter(doc, company);
        return doc;
    }

    public static FlowDocument BuildAdminPrintableDocument(CompanySettings company, string bodyText)
    {
        var (doc, main) = CreateShell(company, "DOCUMENT ADMINISTRATIF",
            "Texte établi par l’administration");

        var body = string.IsNullOrWhiteSpace(bodyText)
            ? "(Aucun texte — saisissez le contenu dans Administration puis enregistrez ou imprimez.)"
            : bodyText.Trim();

        main.Blocks.Add(new Paragraph(new Run(body))
        {
            TextAlignment = TextAlignment.Left,
            Margin = new Thickness(0, 8, 0, 0)
        });

        RegisterPrintPageFooter(doc, company);
        return doc;
    }

    /// <summary>
    /// Feuille imprimable avec uniquement le logo en haut et le pied de page société en bas
    /// (pas de titre, sous-titre, date de génération ni corps).
    /// </summary>
    public static FlowDocument BuildBlankLetterheadDocument(CompanySettings company)
    {
        var doc = new FlowDocument
        {
            PagePadding = new Thickness(48, 40, 48, 48),
            ColumnWidth = double.PositiveInfinity,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11,
            Background = Brushes.White,
            Foreground = new SolidColorBrush(Color.FromRgb(0x0B, 0x1B, 0x33))
        };

        var main = new Section();
        AddHeaderLogoLeft(main, company);
        doc.Blocks.Add(main);
        RegisterPrintPageFooter(doc, company);
        return doc;
    }

    /// <summary>
    /// Modèle de facture vierge (logo + structure de facture), sans donnée métier ni date.
    /// </summary>
    public static FlowDocument BuildBlankInvoiceTemplateDocument(CompanySettings company)
    {
        var (doc, main) = CreateShell(company, "FACTURE N° ............");

        AddKeyValueTable(main, 1, "Locataire",
        [
            ("Nom / raison sociale", "................................................"),
            ("Type", "................................................"),
            ("Téléphone", "................................................"),
            ("E-mail", "................................................"),
            ("RCCM / Pièce d’identité (réf.)", "................................................")
        ]);

        AddKeyValueTable(main, 2, "Véhicule",
        [
            ("Modèle", "................................................"),
            ("Immatriculation", "................................................"),
            ("Catégorie", "................................................"),
            ("Tarif journalier", "................................................")
        ]);

        AddKeyValueTable(main, 3, "Période",
        [
            ("Date de début", ".......... / .......... / .........."),
            ("Fin prévue", ".......... / .......... / .........."),
            ("Retour effectif", ".......... / .......... / ..........")
        ]);

        AddKeyValueTable(main, 4, "Montants (USD)",
        [
            ("Jours prévus", "................................................"),
            ("Jours supplémentaires", "................................................"),
            ("Montant de base", "................................................"),
            ("Pénalité de retard", "................................................"),
            ("Acomptes", "................................................"),
            ("Net à payer", "................................................")
        ], emphasizeLastRow: true);

        RegisterPrintPageFooter(doc, company);
        return doc;
    }

    public static FlowDocument BuildReservationDocument(CompanySettings company, Rental rental, decimal plannedTotal,
        decimal alreadyBilled, decimal remaining)
    {
        var (doc, main) = CreateShell(company, "BON DE RÉSERVATION",
            $"Réf. location n° {rental.Id} — établi le {DateTime.Now:dd/MM/yyyy à HH:mm}");

        AddKeyValueTable(main, 1, "Client",
        [
            ("Nom / raison sociale", rental.Client.FullName),
            ("Téléphone", rental.Client.Phone),
            ("E-mail", rental.Client.Email ?? "—")
        ]);

        var plannedDays = Math.Max(1, (rental.PlannedEndDate.Date - rental.StartDate.Date).Days + 1);
        AddKeyValueTable(main, 2, "Véhicule réservé",
        [
            ("Modèle", rental.Vehicle.BrandModel),
            ("Immatriculation", rental.Vehicle.LicensePlate),
            ("Catégorie", rental.Vehicle.Category?.Name ?? "—"),
            ("Tarif journalier", $"{rental.DailyRateUsd:N2} $")
        ]);

        AddKeyValueTable(main, 3, "Période prévue",
        [
            ("Du", rental.StartDate.ToString("dd/MM/yyyy")),
            ("Au", rental.PlannedEndDate.ToString("dd/MM/yyyy")),
            ("Nombre de jours prévus", plannedDays.ToString())
        ]);

        AddKeyValueTable(main, 4, "Situation financière (prévisionnelle)",
        [
            ("Montant total prévu", $"{plannedTotal:N2} $"),
            ("Déjà facturé (acomptes / paiements)", $"{alreadyBilled:N2} $"),
            ("Reste à régler à ce stade", $"{remaining:N2} $")
        ], emphasizeLastRow: true);

        main.Blocks.Add(new Paragraph(new Run(
            "Ce bon confirme la réservation. Le montant final peut évoluer selon la date réelle de retour et les pénalités éventuelles."))
        {
            Margin = new Thickness(0, 12, 0, 0),
            TextAlignment = TextAlignment.Left,
            Foreground = Brushes.Gray,
            FontSize = 10.5
        });

        RegisterPrintPageFooter(doc, company);
        return doc;
    }

    /// <summary>Paginateur pour impression / PDF : pied de page en bas de page si défini sur le document.</summary>
    public static DocumentPaginator CreatePrintPaginator(FlowDocument doc)
    {
        var inner = ((IDocumentPaginatorSource)doc).DocumentPaginator;
        var footer = FlowDocumentPrintMeta.GetPageFooterLine(doc);
        return string.IsNullOrWhiteSpace(footer)
            ? inner
            : new FooterOverlayDocumentPaginator(inner, footer);
    }

    public static bool PrintDocument(FlowDocument doc, string jobName, Func<string, Task>? exportExcelAsync = null)
    {
        var owner = Application.Current.MainWindow;
        var preview = new PrintPreviewWindow(doc, jobName, exportExcelAsync) { Owner = owner };
        return preview.ShowDialog() == true;
    }

    /// <summary>Écrit le document au format PDF sur le disque (génération directe, sans dialogue d’impression).</summary>
    public static void SaveDocumentToPdf(FlowDocument doc, string filePath)
        => FlowDocumentPdfExport.SaveToPdf(doc, filePath);

    public static string SanitizeFileName(string name)
    {
        var s = string.IsNullOrWhiteSpace(name) ? "Document_GVAL" : name.Trim();
        foreach (var c in Path.GetInvalidFileNameChars())
            s = s.Replace(c, '_');
        return s.Length > 120 ? s[..120] : s;
    }

    /// <summary>Logo en haut de page, aligné à gauche (légèrement plus large que l’ancien bandeau centré).</summary>
    private static void AddHeaderLogoLeft(Section section, CompanySettings company)
    {
        ImageSource? src = null;
        if (!string.IsNullOrWhiteSpace(company.LogoFilePath) && File.Exists(company.LogoFilePath))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(Path.GetFullPath(company.LogoFilePath));
                bmp.EndInit();
                bmp.Freeze();
                src = bmp;
            }
            catch
            {
                /* ignore */
            }
        }

        if (src == null)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri("pack://application:,,,/Assets/LogoGval.png");
                bmp.EndInit();
                bmp.Freeze();
                src = bmp;
            }
            catch
            {
                /* pas de logo */
            }
        }

        if (src == null)
            return;

        const double logoWidth = 248;
        var img = new Image
        {
            Source = src,
            Width = logoWidth,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        var wrap = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 8),
            Child = img
        };
        section.Blocks.Add(new BlockUIContainer(wrap));
    }

    /// <summary>Lignes d’identité et contact pour le pied de page (tout sauf le logo).</summary>
    internal static IReadOnlyList<string> BuildCompanyFooterLines(CompanySettings company)
    {
        var lines = new List<string>();

        var identity = new List<string>();
        if (!string.IsNullOrWhiteSpace(company.LegalName))
            identity.Add(company.LegalName.Trim());
        if (!string.IsNullOrWhiteSpace(company.ActivityLine))
            identity.Add(company.ActivityLine.Trim());
        if (!string.IsNullOrWhiteSpace(company.LegalForm))
            identity.Add(company.LegalForm.Trim());
        if (identity.Count > 0)
            lines.Add(string.Join(" — ", identity));

        var contact = new List<string>();
        if (!string.IsNullOrWhiteSpace(company.AddressLine))
            contact.Add(company.AddressLine.Trim());
        if (!string.IsNullOrWhiteSpace(company.CityLine))
            contact.Add(company.CityLine.Trim());
        if (!string.IsNullOrWhiteSpace(company.Phone))
            contact.Add($"Tél. {company.Phone.Trim()}");
        if (!string.IsNullOrWhiteSpace(company.Email))
            contact.Add(company.Email.Trim());
        if (!string.IsNullOrWhiteSpace(company.Rccm))
            contact.Add($"RCCM : {company.Rccm.Trim()}");
        if (!string.IsNullOrWhiteSpace(company.NifTax))
            contact.Add($"NIF / fiscal : {company.NifTax.Trim()}");
        if (contact.Count > 0)
            lines.Add(string.Join(" · ", contact));

        return lines;
    }

    internal static string? FormatCompanyFooterForPrint(CompanySettings company)
    {
        var lines = BuildCompanyFooterLines(company);
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    /// <summary>Chemin disque du logo pour Excel (logo société ou ressource embarquée).</summary>
    internal static string? ResolveLogoFilePath(CompanySettings company)
    {
        if (!string.IsNullOrWhiteSpace(company.LogoFilePath) && File.Exists(company.LogoFilePath))
            return Path.GetFullPath(company.LogoFilePath);

        var bundled = Path.Combine(AppContext.BaseDirectory, "Assets", "LogoGval.png");
        return File.Exists(bundled) ? bundled : null;
    }

    /// <summary>Une seule ligne horizontale — conservé pour compatibilité interne.</summary>
    internal static string? GetCompanyFooterInlineLine(CompanySettings company) =>
        FormatCompanyFooterForPrint(company);

    /// <summary>Enregistre le pied pour le paginateur d’impression et réserve la marge basse (zone non utilisée par le corps).</summary>
    private static void RegisterPrintPageFooter(FlowDocument doc, CompanySettings company)
    {
        var lines = BuildCompanyFooterLines(company);
        var footerText = lines.Count == 0 ? null : string.Join("\n", lines);
        FlowDocumentPrintMeta.SetPageFooterLine(doc, footerText);
        if (footerText == null)
            return;

        var p = doc.PagePadding;
        const double minBottom = 76;
        var extraPerLine = Math.Max(0, lines.Count - 1) * 14;
        doc.PagePadding = new Thickness(p.Left, p.Top, p.Right, Math.Max(p.Bottom, minBottom + extraPerLine));
    }

    private static void AddKeyValueTable(Section section, int index, string title,
        IReadOnlyList<(string Label, string Value)> rows, bool emphasizeLastRow = false)
    {
        var table = new Table
        {
            Margin = new Thickness(0, 0, 0, 12),
            CellSpacing = 0
        };
        table.Columns.Add(new TableColumn { Width = new GridLength(220) });
        table.Columns.Add(new TableColumn { Width = new GridLength(360) });

        var rg = new TableRowGroup();
        AddTableBannerRow(rg, $"{index}. {title}", null);
        AddTableColumnHeaderRow(rg, "Libellé", "Information");

        for (var i = 0; i < rows.Count; i++)
        {
            var (label, value) = rows[i];
            var last = i == rows.Count - 1 && emphasizeLastRow;
            var kind = DocumentAmountStyles.Classify(label);
            var useLegacyHighlight = last && kind == DocumentAmountStyles.RowKind.Neutral;
            AddTableDataRow(rg, label, value, kind, useLegacyHighlight);
        }

        table.RowGroups.Add(rg);
        section.Blocks.Add(table);
    }

    private static void AddTableBannerRow(TableRowGroup rg, string title, string? subtitle)
    {
        /* Uniquement des blocs « document » (Paragraph / Section). Les UIElement dans BlockUIContainer
           ne s’affichent souvent pas correctement dans FlowDocument à l’impression. */
        var banner = new Section();
        banner.Blocks.Add(new Paragraph(new Run(title))
        {
            FontWeight = FontWeights.Bold,
            FontSize = 12,
            Foreground = PrimaryText,
            Margin = new Thickness(10, 8, 10, subtitle == null ? 8 : 2),
            TextAlignment = TextAlignment.Left
        });
        if (subtitle != null)
        {
            banner.Blocks.Add(new Paragraph(new Run(subtitle))
            {
                FontSize = 9.5,
                Foreground = Brushes.Gray,
                Margin = new Thickness(10, 0, 10, 8),
                TextAlignment = TextAlignment.Left
            });
        }

        rg.Rows.Add(new TableRow
        {
            Cells =
            {
                new TableCell(banner)
                {
                    ColumnSpan = 2,
                    BorderBrush = TableBorder,
                    BorderThickness = new Thickness(1, 1, 1, 0),
                    Background = TableHeaderBg
                }
            }
        });
    }

    private static void AddTableColumnHeaderRow(TableRowGroup rg, string col1, string col2)
    {
        var row = new TableRow();
        row.Cells.Add(MakeHeaderCell(col1, new Thickness(1, 0, 1, 1)));
        row.Cells.Add(MakeHeaderCell(col2, new Thickness(0, 0, 1, 1)));
        rg.Rows.Add(row);
    }

    private static TableCell MakeHeaderCell(string text, Thickness border)
    {
        return new TableCell(new Paragraph(new Run(text) { Foreground = PrimaryText })
        {
            FontWeight = FontWeights.SemiBold,
            FontSize = 10,
            Margin = new Thickness(10, 5, 10, 5),
            TextAlignment = TextAlignment.Left
        })
        {
            BorderBrush = TableBorder,
            BorderThickness = border,
            Background = new SolidColorBrush(Color.FromRgb(0xFA, 0xFB, 0xFC))
        };
    }

    private static void AddTableGroupRow(TableRowGroup rg, string groupTitle)
    {
        var p = new Paragraph(new Run(groupTitle) { Foreground = PrimaryText })
        {
            FontWeight = FontWeights.SemiBold,
            FontSize = 11,
            Margin = new Thickness(10, 7, 10, 7),
            TextAlignment = TextAlignment.Left
        };
        rg.Rows.Add(new TableRow
        {
            Cells =
            {
                new TableCell(p)
                {
                    ColumnSpan = 2,
                    BorderBrush = TableBorder,
                    BorderThickness = new Thickness(1, 0, 1, 1),
                    Background = TableGroupBg
                }
            }
        });
    }

    private static void AddTableDataRow(TableRowGroup rg, string label, string? value,
        DocumentAmountStyles.RowKind kind = DocumentAmountStyles.RowKind.Neutral,
        bool legacyHighlight = false)
    {
        var val = value ?? "—";
        var (labelFg, valueFg, rowBg, boldValue) = DocumentAmountStyles.GetWpfStyle(kind, legacyHighlight);
        var row = new TableRow();
        row.Cells.Add(new TableCell(new Paragraph(new Run(label))
        {
            FontWeight = FontWeights.SemiBold,
            Foreground = labelFg,
            Margin = new Thickness(10, 6, 10, 6),
            TextAlignment = TextAlignment.Left
        })
        {
            BorderBrush = TableBorder,
            BorderThickness = new Thickness(1, 0, 1, 1),
            Background = kind != DocumentAmountStyles.RowKind.Neutral ? rowBg : Brushes.White
        });

        var valuePara = new Paragraph(new Run(val))
        {
            Foreground = valueFg,
            Margin = new Thickness(10, 6, 10, 6),
            TextAlignment = TextAlignment.Left,
            FontWeight = boldValue ? FontWeights.Bold : FontWeights.Normal,
            FontSize = boldValue ? 12.5 : 11
        };
        row.Cells.Add(new TableCell(valuePara)
        {
            BorderBrush = TableBorder,
            BorderThickness = new Thickness(0, 0, 1, 1),
            Background = rowBg
        });
        rg.Rows.Add(row);
    }

    private static void AddTableDataRow(TableRowGroup rg, string label, string? value) =>
        AddTableDataRow(rg, label, value, DocumentAmountStyles.Classify(label));
}
