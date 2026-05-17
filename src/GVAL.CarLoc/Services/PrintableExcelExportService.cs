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
        var row = 1;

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
                ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
                AddPair(ws, ref row, "Total contractuel base + pénalité (USD)", d.FinalContractTotalUsd);
                ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
                AddPair(ws, ref row, "Acomptes avant clôture (USD)", d.AcomptesAvantClotureUsd);
                ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
                AddPair(ws, ref row, "Net facturé à la clôture (USD)", d.FinalNetOnInvoiceUsd);
                ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
                AddPair(ws, ref row, "Dette initiale enregistrée (USD)", d.DetteInitialeUsd);
                ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
                AddPair(ws, ref row, "Ouverture dette le", d.DetteOuverteLe.ToString("dd/MM/yyyy HH:mm"));
                row++;

                AddSection(ws, ref row, "Situation de ce règlement (USD)");
                AddPair(ws, ref row, "Cumul règlements avant ce document", d.ReglementsAnterieursCumulUsd);
                ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
                AddPair(ws, ref row, "Solde dû avant ce paiement", d.SoldeDuAvantCePaiementUsd);
                ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
                AddPair(ws, ref row, "Montant encaissé sur ce document", d.MontantEncaisseSurCeDocumentUsd);
                ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
                ws.Cell(row, 1).Value = "Net à payer ultérieurement (reste dû)";
                ws.Cell(row, 1).Style.Font.Bold = true;
                ws.Cell(row, 2).Value = d.NetAPayerUlterieurementUsd;
                ws.Cell(row, 2).Style.Font.Bold = true;
                ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0.00";
                row++;
            }
            else
            {
                AddSection(ws, ref row, "Paiement (USD)");
                ws.Cell(row, 1).Value = "Montant encaissé (règlement dette)";
                ws.Cell(row, 2).Value = inv.TotalAmountUsd;
                ws.Cell(row, 2).Style.Font.Bold = true;
                ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0.00";
                row++;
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
        ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
        AddPair(ws, ref row, "Total global (base + pénalité)", globalToDate);
        ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
        if (inv.Kind == InvoiceKind.Acompte)
        {
            var netToPay = Math.Max(0m, globalToDate - (acompteBeforeCurrent + inv.TotalAmountUsd));
            AddPair(ws, ref row, "Acomptes déjà versés (avant cette facture)", acompteBeforeCurrent);
            ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
            AddPair(ws, ref row, "Acompte versé (cette facture)", inv.TotalAmountUsd);
            ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 1).Value = "Net à payer (reste)";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 2).Value = netToPay;
            ws.Cell(row, 2).Style.Font.Bold = true;
            ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }
        else
        {
            AddPair(ws, ref row, "Acomptes (cette location)", acompteSumForRental);
            ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 1).Value = "Net à payer (cette facture)";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 2).Value = inv.TotalAmountUsd;
            ws.Cell(row, 2).Style.Font.Bold = true;
            ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0.00";
            row++;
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
        string? periodSubtitle = null)
    {
        using var wb = new XLWorkbook();
        wb.Properties.Title = "Rapport d’activité GVAL";
        var ws = wb.Worksheets.Add("Rapport");
        var row = 1;

        ws.Cell(row, 1).Value = "RAPPORT D’ACTIVITÉ";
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
            ws.Cell(row - 1, 2).Style.NumberFormat.Format = "#,##0.00";
        }

        AddSection(ws, ref row, "Comment lire ce rapport");
        AddPair(ws, ref row, "Encaissements",
            "Somme encaissée via acomptes + règlements dette sur la période. Les factures finales ne comptent pas ici comme encaissement.");
        AddPair(ws, ref row, "Finales — net et pénalités",
            "Ventilation du net : acomptes imputés à la base en premier ; pénalité brute peut dépasser la part pénalité dans le net.");
        AddPair(ws, ref row, "Volume et créances",
            "Volume = toutes factures. Base = bases finales − acomptes. Pénalité = pénalités finales − règl. sur pénalité.");
        row++;

        AddSection(ws, ref row, "Encaissements (période)");
        AddPair(ws, ref row, "Nombre de factures émises", s.InvoiceCount.ToString());
        AddMoney("Acomptes encaissés", s.AcomptesEncaissesUsd);
        AddMoney("Règlements de dette encaissés", s.ReglementsDetteEncaissesUsd);
        AddMoney("Total encaissé (acomptes + règl. dette)", s.TotalEncaisseUsd);
        row++;

        AddSection(ws, ref row, "Volume facturation (période)");
        AddMoney("Total volume tout type", s.VolumeFacturesUsd);
        AddMoney("Somme des bases contractuelles (finales)", s.SommeBasesContractuellesUsd);
        AddMoney("Somme des pénalités (finales)", s.PenalitesSurFinalesUsd);
        row++;

        AddSection(ws, ref row, "Règlements de dette — ventilation (période)");
        AddMoney("Créance base = bases contractuelles − acomptes", s.CreanceBaseFormuleUsd);
        AddMoney("Créance pénalité = pénalités − règl. sur pénalités", s.CreancePenaliteFormuleUsd);
        AddMoney("Règlements dette imputés à la part base", s.ReglementsDetteSurBaseUsd);
        AddMoney("Règlements dette imputés à la part pénalité", s.ReglementsDetteSurPenaliteUsd);
        row++;

        AddSection(ws, ref row, "Facturation à la clôture (période)");
        AddMoney("Somme des nets sur factures finales", s.FinalesNetFactureUsd);
        AddMoney("Dont part base contractuelle dans le net", s.FinalesNetPartBaseUsd);
        AddMoney("Dont part pénalité dans le net", s.FinalesNetPartPenaliteUsd);
        AddPair(ws, ref row, "Rappel", "Part base + part pénalité (dans le net) = net ; net > 0 ouvre une dette.");
        row++;

        AddSection(ws, ref row, "Locations et retards");
        AddPair(ws, ref row, "Locations clôturées (retour dans la période)", s.CompletedRentals.ToString());
        AddPair(ws, ref row, "Factures finales avec jours supplémentaires", s.FinalesAvecRetardCount.ToString());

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
        var row = 1;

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
        var row = 1;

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

    private static void AppendCompanyFooterRows(IXLWorksheet ws, ref int row, CompanySettings c)
    {
        var line = PrintLayoutService.GetCompanyFooterInlineLine(c);
        if (line == null)
            return;

        row++;
        ws.Cell(row, 1).Value = line;
        ws.Range(row, 1, row, 2).Merge();
        ws.Cell(row, 1).Style.Font.FontColor = XLColor.FromHtml("#334155");
        ws.Cell(row, 1).Style.Font.FontSize = 10;
        ws.Cell(row, 1).Style.Alignment.WrapText = true;
        ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        row++;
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
        row++;
    }

    private static void AddPair(IXLWorksheet ws, ref int row, string label, decimal value)
    {
        ws.Cell(row, 1).Value = label;
        ws.Cell(row, 2).Value = value;
        row++;
    }
}
