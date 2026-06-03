using ClosedXML.Excel;
using GVAL.CarLoc.Models;

namespace GVAL.CarLoc.Services;

/// <summary>Export Excel des mêmes contenus que les documents imprimables (aperçu).</summary>
public static class PrintableExcelExportService
{
    public static Task ExportInvoiceAsync(
        string filePath,
        Invoice inv,
        CompanySettings company,
        decimal acompteSumForRental = 0m,
        decimal acompteBeforeCurrent = 0m,
        DebtSettlementPrintInfo? debtSettlementPrintInfo = null)
    {
        var r = inv.Rental;
        var cl = r.Client;
        var v = r.Vehicle;
        var cat = v.Category;

        using var wb = new XLWorkbook();
        wb.Properties.Title = $"Facture GVAL n° {inv.Id}";
        var ws = wb.Worksheets.Add("Facture");
        var row = PlaceExcelLogoTopLeft(ws, company);

        if (inv.Kind == InvoiceKind.ReglementDette)
        {
            ws.Cell(row, 1).Value = "REÇU — RÈGLEMENT DE DETTE";
            ws.Range(row, 1, row, 2).Merge().Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Font.FontSize = 14;
            row += 2;
            ws.Cell(row, 1).Value = "Référence";
            ws.Cell(row, 2).Value = inv.Id;
            row++;
            ws.Cell(row, 1).Value = "Émis le";
            ws.Cell(row, 2).Value = inv.IssuedAt;
            ws.Cell(row, 2).Style.DateFormat.Format = "dd/MM/yyyy hh:mm";
            row += 2;
            var rent = inv.Rental;
            var client = rent.Client;
            var veh = rent.Vehicle;
            AddSection(ws, ref row, "Locataire");
            AddPair(ws, ref row, "Nom / raison sociale", client.FullName);
            AddPair(ws, ref row, "Type", client.TypeLibelle);
            AddPair(ws, ref row, "Téléphone", client.Phone);
            AddPair(ws, ref row, "E-mail", client.Email);
            row++;
            AddSection(ws, ref row, "Référence location");
            AddPair(ws, ref row, "N° location", rent.Id);
            AddPair(ws, ref row, "Véhicule", $"{veh.BrandModel} — {veh.LicensePlate}");
            AddPair(ws, ref row, "Période (début — fin prévue)",
                $"{rent.StartDate:dd/MM/yyyy} — {rent.PlannedEndDate:dd/MM/yyyy}");
            AddPair(ws, ref row, "Tarif journalier (contrat)", rent.DailyRateUsd);
            ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
            AddPair(ws, ref row, "Retour effectif",
                rent.ActualEndDate.HasValue ? rent.ActualEndDate.Value.ToString("dd/MM/yyyy") : "—");
            row++;

            if (debtSettlementPrintInfo != null)
            {
                var d = debtSettlementPrintInfo;
                AddSection(ws, ref row, "Origine de la dette (facture finale)");
                AddPair(ws, ref row, "Facture finale n°", d.FinalInvoiceId.ToString());
                AddPair(ws, ref row, "Émise le", d.FinalInvoiceIssuedAt.ToString("dd/MM/yyyy HH:mm"));
                AddPair(ws, ref row, "Jours prévus / supplémentaires", $"{d.FinalPlannedDays} / {d.FinalExtraDays}");
                AddPair(ws, ref row, "Montant de base (USD)", d.FinalBaseUsd);
                ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
                AddPair(ws, ref row, "Pénalité (USD)", d.FinalPenaltyUsd);
                AddPair(ws, ref row, "Total contractuel base + pénalité (USD)", d.FinalContractTotalUsd);
                AddPair(ws, ref row, "Acomptes avant clôture (USD)", d.AcomptesAvantClotureUsd);
                AddPair(ws, ref row, "Net facturé à la clôture (USD)", d.FinalNetOnInvoiceUsd);
                AddPair(ws, ref row, "Dette initiale enregistrée (USD)", d.DetteInitialeUsd);
                AddPair(ws, ref row, "Ouverture dette le", d.DetteOuverteLe.ToString("dd/MM/yyyy HH:mm"));
                row++;

                AddSection(ws, ref row, "Situation de ce règlement (USD)");
                AddPair(ws, ref row, "Cumul règlements avant ce document", d.ReglementsAnterieursCumulUsd);
                AddPair(ws, ref row, "Solde dû avant ce paiement", d.SoldeDuAvantCePaiementUsd);
                AddPair(ws, ref row, "Montant encaissé sur ce document", d.MontantEncaisseSurCeDocumentUsd);
                AddPair(ws, ref row, "Net à payer ultérieurement (reste dû)", d.NetAPayerUlterieurementUsd);
            }
            else
            {
                AddSection(ws, ref row, "Paiement (USD)");
                AddPair(ws, ref row, "Montant encaissé (règlement dette)", inv.TotalAmountUsd);
            }

            if (!string.IsNullOrWhiteSpace(inv.Notes))
            {
                row++;
                AddSection(ws, ref row, "Détail textuel");
                ws.Cell(row, 1).Value = inv.Notes;
                ws.Range(row, 1, row, 2).Merge();
                ws.Cell(row, 1).Style.Alignment.WrapText = true;
                row++;
            }

            AppendCompanyFooterRows(ws, ref row, company);
            ws.Column(1).Width = 40;
            ws.Column(2).Width = 28;
            wb.SaveAs(filePath);
            return Task.CompletedTask;
        }

        var docTitle = inv.Kind == InvoiceKind.Acompte ? "FACTURE D'ACOMPTE" : "FACTURE FINALE DE LOCATION";
        ws.Cell(row, 1).Value = docTitle;
        ws.Range(row, 1, row, 2).Merge().Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        ws.Cell(row, 1).Value = "Référence";
        ws.Cell(row, 2).Value = inv.Id;
        row++;
        ws.Cell(row, 1).Value = "Émise le";
        ws.Cell(row, 2).Value = inv.IssuedAt;
        ws.Cell(row, 2).Style.DateFormat.Format = "dd/MM/yyyy hh:mm";
        row += 2;

        AddSection(ws, ref row, "Locataire");
        AddPair(ws, ref row, "Nom / raison sociale", cl.FullName);
        AddPair(ws, ref row, "Type", cl.TypeLibelle);
        AddPair(ws, ref row, "Téléphone", cl.Phone);
        AddPair(ws, ref row, "E-mail", cl.Email);
        AddPair(ws, ref row, cl.Kind == ClientKind.Entreprise ? "RCCM (client)" : "Pièce d’identité (réf.)",
            cl.Kind == ClientKind.Entreprise ? cl.RccmNumber : cl.IdDocument);
        row++;

        AddSection(ws, ref row, "Véhicule");
        AddPair(ws, ref row, "Modèle", v.BrandModel);
        AddPair(ws, ref row, "Immatriculation", v.LicensePlate);
        AddPair(ws, ref row, "Catégorie", cat?.Name);
        AddPair(ws, ref row, "Tarif journalier (contrat)", $"{r.DailyRateUsd:N2} $");
        row++;

        AddSection(ws, ref row, "Période");
        AddPair(ws, ref row, "Date de début", r.StartDate.ToString("dd/MM/yyyy"));
        AddPair(ws, ref row, "Fin prévue", r.PlannedEndDate.ToString("dd/MM/yyyy"));
        if (inv.Kind != InvoiceKind.Acompte)
            AddPair(ws, ref row, "Retour effectif",
                r.ActualEndDate.HasValue ? r.ActualEndDate.Value.ToString("dd/MM/yyyy") : "—");
        row++;

        AddSection(ws, ref row, "Montants (USD)");
        var globalToDate = inv.BaseAmountUsd + inv.PenaltyAmountUsd;
        AddPair(ws, ref row, "Jours prévus", inv.PlannedDays.ToString());
        AddPair(ws, ref row, "Jours supplémentaires", inv.ExtraDays.ToString());
        AddPair(ws, ref row, "Montant de base (location prévue)", inv.BaseAmountUsd);
        ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
        AddPair(ws, ref row, "Pénalité de retard", inv.PenaltyAmountUsd);
        AddPair(ws, ref row, "Total global (base + pénalité)", globalToDate);
        if (inv.Kind == InvoiceKind.Acompte)
        {
            var netToPay = Math.Max(0m, globalToDate - (acompteBeforeCurrent + inv.TotalAmountUsd));
            AddPair(ws, ref row, "Acomptes déjà versés (avant cette facture)", acompteBeforeCurrent);
            AddPair(ws, ref row, "Montant encaissé (cette facture)", inv.TotalAmountUsd);
            AddPair(ws, ref row, "Net à payer (reste)", netToPay);
        }
        else
        {
            AddPair(ws, ref row, "Acomptes (cette location)", acompteSumForRental);
            AddPair(ws, ref row, "Net à payer (cette facture)", inv.TotalAmountUsd);
        }

        if (!string.IsNullOrWhiteSpace(inv.Notes))
        {
            row++;
            AddSection(ws, ref row, "Remarques");
            ws.Cell(row, 1).Value = inv.Notes;
            ws.Range(row, 1, row, 2).Merge();
            row++;
        }

        AppendCompanyFooterRows(ws, ref row, company);

        ws.Column(1).Width = 32;
        ws.Column(2).Width = 48;
        wb.SaveAs(filePath);
        return Task.CompletedTask;
    }

    public static Task ExportActivityReportAsync(string filePath, CompanySettings company, ActivityReportSummary s,
        string? periodSubtitle = null, bool cashierScopeOnly = false)
    {
        using var wb = new XLWorkbook();
        wb.Properties.Title = cashierScopeOnly ? "Ma caisse GVAL" : "Rapport d’activité GVAL";
        var ws = wb.Worksheets.Add(cashierScopeOnly ? "Ma caisse" : "Rapport");
        var row = PlaceExcelLogoTopLeft(ws, company);

        ws.Cell(row, 1).Value = cashierScopeOnly ? "MA CAISSE" : "RAPPORT D’ACTIVITÉ";
        ws.Range(row, 1, row, 2).Merge().Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        if (!string.IsNullOrWhiteSpace(periodSubtitle))
        {
            ws.Cell(row, 1).Value = periodSubtitle.Trim();
            ws.Range(row, 1, row, 2).Merge();
            row += 2;
        }
        else
        {
            ws.Cell(row, 1).Value = "Généré le";
            ws.Cell(row, 2).Value = DateTime.Now;
            ws.Cell(row, 2).Style.DateFormat.Format = "dd/MM/yyyy hh:mm";
            row += 2;
        }

        void AddMoney(string label, decimal value)
        {
            AddPair(ws, ref row, label, value);
        }

        AddSection(ws, ref row, "Trésorerie");
        AddPair(ws, ref row, "Factures émises", s.InvoiceCount.ToString());
        AddMoney("Acomptes", s.AcomptesEncaissesUsd);
        AddMoney("Règlements dette", s.ReglementsDetteEncaissesUsd);
        AddMoney("Total encaissé", s.TotalEncaisseUsd);

        if (!cashierScopeOnly)
        {
            row++;
            AddSection(ws, ref row, "Attendu et dettes");
            AddMoney("Total attendu", s.VolumeFacturesUsd);
            AddMoney("Dont acomptes", s.AcomptesEncaissesUsd);
            AddMoney("Dont dettes ouvertes", s.NouvellesDettesInitialUsd);
            AddMoney("Encours", s.EncoursDettesUsd);
            row++;

            AddSection(ws, ref row, "Clôture");
            AddMoney("Net finales", s.FinalesNetFactureUsd);
            AddMoney("Part base net", s.FinalesNetPartBaseUsd);
            AddMoney("Part pénalité net", s.FinalesNetPartPenaliteUsd);
            AddMoney("Bases brutes (finales)", s.BasesBrutesFinalesUsd);
            AddMoney("Pénalités brutes (finales)", s.PenalitesBrutesFinalesUsd);
            AddMoney("Créance base", s.CreanceBaseUsd);
            AddMoney("Créance pénalité", s.CreancePenaliteUsd);
            AddMoney("Règl. période → base (clôtures période)", s.ReglementsDetteSurBaseUsd);
            AddMoney("Règl. période → pénalité (clôtures période)", s.ReglementsDetteSurPenaliteUsd);
            AddMoney("Règl. période (autres clôtures)", s.ReglementsDetteHorsCloturesPeriodeUsd);
            row++;

            AddSection(ws, ref row, "Activité");
            AddPair(ws, ref row, "Locations clôturées", s.CompletedRentals.ToString());
            AddPair(ws, ref row, "Finales avec retard", s.FinalesAvecRetardCount.ToString());
        }

        AppendCompanyFooterRows(ws, ref row, company);

        ws.Column(1).Width = 42;
        ws.Column(2).Width = 22;
        wb.SaveAs(filePath);
        return Task.CompletedTask;
    }

    public static Task ExportReservationAsync(string filePath, Rental rental, CompanySettings company,
        decimal plannedTotal,
        decimal alreadyBilled, decimal remaining)
    {
        var cl = rental.Client;
        var v = rental.Vehicle;
        var cat = v.Category;
        var plannedDays = Math.Max(1, (rental.PlannedEndDate.Date - rental.StartDate.Date).Days + 1);

        using var wb = new XLWorkbook();
        wb.Properties.Title = $"Bon de réservation n° {rental.Id}";
        var ws = wb.Worksheets.Add("Réservation");
        var row = PlaceExcelLogoTopLeft(ws, company);

        ws.Cell(row, 1).Value = "BON DE RÉSERVATION";
        ws.Range(row, 1, row, 2).Merge().Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        ws.Cell(row, 1).Value = "Réf. location";
        ws.Cell(row, 2).Value = rental.Id;
        row++;
        ws.Cell(row, 1).Value = "Établi le";
        ws.Cell(row, 2).Value = DateTime.Now;
        ws.Cell(row, 2).Style.DateFormat.Format = "dd/MM/yyyy hh:mm";
        row += 2;

        AddSection(ws, ref row, "Client");
        AddPair(ws, ref row, "Nom / raison sociale", cl.FullName);
        AddPair(ws, ref row, "Téléphone", cl.Phone);
        AddPair(ws, ref row, "E-mail", cl.Email);
        row++;

        AddSection(ws, ref row, "Véhicule réservé");
        AddPair(ws, ref row, "Modèle", v.BrandModel);
        AddPair(ws, ref row, "Immatriculation", v.LicensePlate);
        AddPair(ws, ref row, "Catégorie", cat?.Name);
        AddPair(ws, ref row, "Tarif journalier", $"{rental.DailyRateUsd:N2} $");
        row++;

        AddSection(ws, ref row, "Période prévue");
        AddPair(ws, ref row, "Du", rental.StartDate.ToString("dd/MM/yyyy"));
        AddPair(ws, ref row, "Au", rental.PlannedEndDate.ToString("dd/MM/yyyy"));
        AddPair(ws, ref row, "Nombre de jours prévus", plannedDays.ToString());
        row++;

        AddSection(ws, ref row, "Situation financière (prévisionnelle)");
        AddPair(ws, ref row, "Montant total prévu", plannedTotal);
        ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
        AddPair(ws, ref row, "Déjà facturé (acomptes / paiements)", alreadyBilled);
        ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
        ws.Cell(row, 1).Value = "Reste à régler à ce stade";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 2).Value = remaining;
        ws.Cell(row, 2).Style.Font.Bold = true;
        ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0.00";
        row += 2;

        ws.Cell(row, 1).Value =
            "Ce bon confirme la réservation. Le montant final peut évoluer selon la date réelle de retour et les pénalités éventuelles.";
        ws.Range(row, 1, row, 2).Merge();
        ws.Cell(row, 1).Style.Font.Italic = true;
        row++;

        AppendCompanyFooterRows(ws, ref row, company);

        ws.Column(1).Width = 34;
        ws.Column(2).Width = 24;
        wb.SaveAs(filePath);
        return Task.CompletedTask;
    }

    public static Task ExportAdminDocumentAsync(string filePath, string bodyText, CompanySettings company)
    {
        using var wb = new XLWorkbook();
        wb.Properties.Title = "Document administratif GVAL";
        var ws = wb.Worksheets.Add("Document");
        var row = PlaceExcelLogoTopLeft(ws, company);

        ws.Cell(row, 1).Value = "DOCUMENT ADMINISTRATIF";
        ws.Range(row, 1, row, 2).Merge().Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        var body = string.IsNullOrWhiteSpace(bodyText)
            ? "(Aucun texte.)"
            : bodyText.Trim();
        ws.Cell(row, 1).Value = body;
        ws.Cell(row, 1).Style.Alignment.WrapText = true;
        ws.Range(row, 1, row, 2).Merge();
        ws.Row(row).AdjustToContents();
        row++;

        AppendCompanyFooterRows(ws, ref row, company);

        ws.Column(1).Width = 50;
        ws.Column(2).Width = 20;
        wb.SaveAs(filePath);
        return Task.CompletedTask;
    }

    private static int PlaceExcelLogoTopLeft(IXLWorksheet ws, CompanySettings company, int startRow = 1)
    {
        var path = PrintLayoutService.ResolveLogoFilePath(company);
        if (path == null)
            return startRow;

        try
        {
            var pic = ws.AddPicture(path);
            pic.MoveTo(ws.Cell(startRow, 1));
            const double targetWidth = 200;
            var scale = targetWidth / pic.Width;
            pic.Width = (int)targetWidth;
            pic.Height = (int)Math.Round(pic.Height * scale);
            return startRow + Math.Max(4, (int)Math.Ceiling(pic.Height / 20.0));
        }
        catch
        {
            return startRow;
        }
    }

    private static void AppendCompanyFooterRows(IXLWorksheet ws, ref int row, CompanySettings c)
    {
        var lines = PrintLayoutService.BuildCompanyFooterLines(c);
        if (lines.Count == 0)
            return;

        row++;
        foreach (var line in lines)
        {
            ws.Cell(row, 1).Value = line;
            ws.Range(row, 1, row, 2).Merge();
            ws.Cell(row, 1).Style.Font.FontColor = XLColor.FromHtml("#334155");
            ws.Cell(row, 1).Style.Font.FontSize = 10;
            ws.Cell(row, 1).Style.Alignment.WrapText = true;
            ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row++;
        }
    }

    private static void AddSection(IXLWorksheet ws, ref int row, string title)
    {
        ws.Cell(row, 1).Value = title;
        ws.Range(row, 1, row, 2).Merge();
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF8");
        row++;
    }

    private static void AddPair(IXLWorksheet ws, ref int row, string label, string? value)
    {
        ws.Cell(row, 1).Value = label;
        ws.Cell(row, 2).Value = string.IsNullOrWhiteSpace(value) ? "—" : value;
        DocumentAmountStyles.ApplyExcelRow(ws, row, label);
        row++;
    }

    private static void AddPair(IXLWorksheet ws, ref int row, string label, decimal value)
    {
        ws.Cell(row, 1).Value = label;
        ws.Cell(row, 2).Value = value;
        ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0.00";
        DocumentAmountStyles.ApplyExcelRow(ws, row, label);
        row++;
    }
}
