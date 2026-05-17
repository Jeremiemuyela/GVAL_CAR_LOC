using ClosedXML.Excel;
using GVAL.CarLoc.Data;
using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Services;

/// <summary>Export Excel réservé à l’administration (plusieurs feuilles).</summary>
public static class AdminExcelExportService
{
    public static async Task ExportToFileAsync(IDbContextFactory<AppDbContext> factory, string filePath,
        CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        using var wb = new XLWorkbook();
        wb.Properties.Title = "Export GVAL CarLoc";
        wb.Properties.Author = "GVAL CarLoc";

        await AddCompanySheetAsync(db, wb, cancellationToken);
        await AddClientsSheetAsync(db, wb, cancellationToken);
        await AddVehiclesSheetAsync(db, wb, cancellationToken);
        await AddRentalsSheetAsync(db, wb, cancellationToken);
        await AddInvoicesSheetAsync(db, wb, cancellationToken);
        await AddUsersSheetAsync(db, wb, cancellationToken);

        wb.SaveAs(filePath);
    }

    private static async Task AddCompanySheetAsync(AppDbContext db, XLWorkbook wb,
        CancellationToken cancellationToken)
    {
        var ws = wb.Worksheets.Add("Société");
        var c = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1, cancellationToken);
        if (c == null)
        {
            ws.Cell(1, 1).Value = "Aucune donnée société.";
            return;
        }

        var headers = new[]
        {
            "Id", "Raison sociale", "Activité", "Forme juridique", "Adresse", "Ville / pays", "Téléphone", "E-mail",
            "RCCM", "NIF / fiscal", "Chemin logo", "Notes admin (extrait)"
        };
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];

        ws.Cell(2, 1).Value = c.Id;
        ws.Cell(2, 2).Value = c.LegalName;
        ws.Cell(2, 3).Value = c.ActivityLine;
        ws.Cell(2, 4).Value = c.LegalForm;
        ws.Cell(2, 5).Value = c.AddressLine ?? "";
        ws.Cell(2, 6).Value = c.CityLine ?? "";
        ws.Cell(2, 7).Value = c.Phone ?? "";
        ws.Cell(2, 8).Value = c.Email ?? "";
        ws.Cell(2, 9).Value = c.Rccm ?? "";
        ws.Cell(2, 10).Value = c.NifTax ?? "";
        ws.Cell(2, 11).Value = c.LogoFilePath ?? "";
        var notes = c.AdminPrintableNotes ?? "";
        if (notes.Length > 5000)
            notes = notes[..5000] + "…";
        ws.Cell(2, 12).Value = notes;

        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
    }

    private static async Task AddClientsSheetAsync(AppDbContext db, XLWorkbook wb, CancellationToken cancellationToken)
    {
        var ws = wb.Worksheets.Add("Clients");
        var headers = new[]
        {
            "Id", "Type", "Nom / raison sociale", "Téléphone", "E-mail", "Identité / RCCM", "Créé le"
        };
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];

        var list = await db.Clients.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);
        var row = 2;
        foreach (var x in list)
        {
            ws.Cell(row, 1).Value = x.Id;
            ws.Cell(row, 2).Value = x.TypeLibelle;
            ws.Cell(row, 3).Value = x.FullName;
            ws.Cell(row, 4).Value = x.Phone;
            ws.Cell(row, 5).Value = x.Email ?? "";
            ws.Cell(row, 6).Value = x.IdentiteOuRccm ?? "";
            ws.Cell(row, 7).Value = x.CreatedAt.ToLocalTime();
            ws.Cell(row, 7).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
            row++;
        }

        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
    }

    private static async Task AddVehiclesSheetAsync(AppDbContext db, XLWorkbook wb, CancellationToken cancellationToken)
    {
        var ws = wb.Worksheets.Add("Véhicules");
        var headers = new[] { "Id", "Catégorie", "Modèle", "Immatriculation", "Statut" };
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];

        var list = await db.Vehicles
            .AsNoTracking()
            .Include(v => v.Category)
            .OrderBy(v => v.LicensePlate)
            .ToListAsync(cancellationToken);

        var row = 2;
        foreach (var v in list)
        {
            ws.Cell(row, 1).Value = v.Id;
            ws.Cell(row, 2).Value = v.Category?.Name ?? "";
            ws.Cell(row, 3).Value = v.BrandModel;
            ws.Cell(row, 4).Value = v.LicensePlate;
            ws.Cell(row, 5).Value = v.ActiveStateLabel;
            row++;
        }

        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
    }

    private static async Task AddRentalsSheetAsync(AppDbContext db, XLWorkbook wb, CancellationToken cancellationToken)
    {
        var ws = wb.Worksheets.Add("Locations");
        var headers = new[]
        {
            "Id", "Statut", "Client", "Véhicule", "Immat.", "Début", "Fin prévue", "Retour réel", "Tarif / jour ($)",
            "Créée par (user id)"
        };
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];

        var list = await db.Rentals
            .AsNoTracking()
            .Include(r => r.Client)
            .Include(r => r.Vehicle)
            .OrderByDescending(r => r.StartDate)
            .ToListAsync(cancellationToken);

        var row = 2;
        foreach (var r in list)
        {
            ws.Cell(row, 1).Value = r.Id;
            ws.Cell(row, 2).Value = StatutLocation(r.Status);
            ws.Cell(row, 3).Value = r.Client.FullName;
            ws.Cell(row, 4).Value = r.Vehicle.BrandModel;
            ws.Cell(row, 5).Value = r.Vehicle.LicensePlate;
            ws.Cell(row, 6).Value = r.StartDate.Date;
            ws.Cell(row, 6).Style.DateFormat.Format = "dd/MM/yyyy";
            ws.Cell(row, 7).Value = r.PlannedEndDate.Date;
            ws.Cell(row, 7).Style.DateFormat.Format = "dd/MM/yyyy";
            ws.Cell(row, 8).Value = r.ActualEndDate?.Date;
            if (r.ActualEndDate.HasValue)
                ws.Cell(row, 8).Style.DateFormat.Format = "dd/MM/yyyy";
            ws.Cell(row, 9).Value = r.DailyRateUsd;
            ws.Cell(row, 10).Value = r.CreatedByUserId;
            row++;
        }

        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
    }

    private static async Task AddInvoicesSheetAsync(AppDbContext db, XLWorkbook wb, CancellationToken cancellationToken)
    {
        var ws = wb.Worksheets.Add("Factures");
        var headers = new[]
        {
            "Id", "Type", "Date émission", "Location id", "Client", "J. prévus", "J. extra", "Base ($)", "Pénalité ($)",
            "Total ($)", "Émis par (user id)"
        };
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];

        var list = await db.Invoices
            .AsNoTracking()
            .Include(i => i.Rental)
            .ThenInclude(r => r.Client)
            .OrderByDescending(i => i.IssuedAt)
            .ToListAsync(cancellationToken);

        var row = 2;
        foreach (var i in list)
        {
            ws.Cell(row, 1).Value = i.Id;
            ws.Cell(row, 2).Value = i.TypeLibelle;
            ws.Cell(row, 3).Value = i.IssuedAt.ToLocalTime();
            ws.Cell(row, 3).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
            ws.Cell(row, 4).Value = i.RentalId;
            ws.Cell(row, 5).Value = i.Rental.Client.FullName;
            ws.Cell(row, 6).Value = i.PlannedDays;
            ws.Cell(row, 7).Value = i.ExtraDays;
            ws.Cell(row, 8).Value = i.BaseAmountUsd;
            ws.Cell(row, 9).Value = i.PenaltyAmountUsd;
            ws.Cell(row, 10).Value = i.TotalAmountUsd;
            ws.Cell(row, 11).Value = i.IssuedByUserId;
            row++;
        }

        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
    }

    private static async Task AddUsersSheetAsync(AppDbContext db, XLWorkbook wb, CancellationToken cancellationToken)
    {
        var ws = wb.Worksheets.Add("Utilisateurs");
        var headers = new[] { "Id", "Identifiant", "Nom affiché", "Rôle" };
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];

        var list = await db.Users.AsNoTracking().OrderBy(u => u.Username).ToListAsync(cancellationToken);
        var row = 2;
        foreach (var u in list)
        {
            ws.Cell(row, 1).Value = u.Id;
            ws.Cell(row, 2).Value = u.Username;
            ws.Cell(row, 3).Value = u.DisplayName;
            ws.Cell(row, 4).Value = u.Role == UserRole.Admin ? "Administrateur" : "Caissier";
            row++;
        }

        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
    }

    private static string StatutLocation(RentalStatus s) =>
        s switch
        {
            RentalStatus.Active => "Active",
            RentalStatus.Completed => "Clôturée",
            RentalStatus.Cancelled => "Annulée",
            _ => s.ToString()
        };
}
