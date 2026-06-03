using GVAL.CarLoc.Models;
using GVAL.CarLoc.Services;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Data;

/// <summary>Jeux de données fictives pour tester tableaux de bord, rapports, dettes, etc.</summary>
public static class DemoDataSeeder
{
    public const string DemoPrefix = "[Démo] ";

    public static bool HasDemoData(AppDbContext db) =>
        db.Clients.Any(c => c.FullName.StartsWith(DemoPrefix));

    public static async Task<string> SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (HasDemoData(db))
            return "Des données de démonstration existent déjà (clients commençant par « [Démo] »).";

        if (!await db.Users.AnyAsync(ct))
            return "Créez d’abord les utilisateurs (premier démarrage de l’application).";

        if (!await db.VehicleCategories.AnyAsync(ct))
            return "Créez d’abord les catégories de véhicules.";

        var admin = await db.Users.FirstAsync(u => u.Role == UserRole.Admin, ct);
        var cashier = await db.Users.FirstOrDefaultAsync(u => u.Role == UserRole.Caissier, ct) ?? admin;
        var jeepCat = await db.VehicleCategories.FirstAsync(c => c.Name == "Jeep", ct);
        var minivanCat = await db.VehicleCategories.FirstAsync(c => c.Name == "Minivan", ct);

        var today = DateTime.Today;
        var now = DateTime.UtcNow;

        var clients = new[]
        {
            new Client
            {
                Kind = ClientKind.Individu,
                FullName = DemoPrefix + "Jean Mukendi",
                Phone = "+243812345601",
                Email = "jean.mukendi@demo.com",
                IdDocument = "ID-KIN-001",
                CreatedAt = now.AddDays(-30)
            },
            new Client
            {
                Kind = ClientKind.Entreprise,
                FullName = DemoPrefix + "Trans-Kin Logistics SARL",
                Phone = "+243812345602",
                Email = "contact@transkin-demo.com",
                RccmNumber = "RCCM/CD/KIN/RCC-2024-B12345",
                CreatedAt = now.AddDays(-25)
            },
            new Client
            {
                Kind = ClientKind.Individu,
                FullName = DemoPrefix + "Marie Kabila",
                Phone = "+243812345603",
                Email = "marie.kabila@demo.com",
                IdDocument = "ID-KIN-002",
                CreatedAt = now.AddDays(-20)
            }
        };
        db.Clients.AddRange(clients);

        var vehicles = new[]
        {
            new Vehicle
            {
                Category = jeepCat,
                BrandModel = "Toyota Land Cruiser",
                LicensePlate = "DEMO-JEEP1",
                Status = VehicleStatus.Active
            },
            new Vehicle
            {
                Category = minivanCat,
                BrandModel = "Toyota Hiace",
                LicensePlate = "DEMO-MINI1",
                Status = VehicleStatus.Active
            },
            new Vehicle
            {
                Category = jeepCat,
                BrandModel = "Mitsubishi Pajero",
                LicensePlate = "DEMO-JEEP2",
                Status = VehicleStatus.Active
            }
        };
        db.Vehicles.AddRange(vehicles);

        await db.SaveChangesAsync(ct);

        var jean = clients[0];
        var transkin = clients[1];
        var marie = clients[2];
        var vJeep1 = vehicles[0];
        var vMini = vehicles[1];
        var vJeep2 = vehicles[2];

        // Location active + acompte
        var activeStart = today.AddDays(-2);
        var activePlannedEnd = today.AddDays(5);
        var rateActive = jeepCat.DailyRateUsd;
        var rentalActive = new Rental
        {
            ClientId = jean.Id,
            VehicleId = vJeep1.Id,
            StartDate = activeStart,
            PlannedEndDate = activePlannedEnd,
            DailyRateUsd = rateActive,
            Status = RentalStatus.Active,
            CreatedByUserId = cashier.Id
        };
        rentalActive.Invoices.Add(new Invoice
        {
            Kind = InvoiceKind.Acompte,
            IssuedAt = activeStart.AddHours(10).ToUniversalTime(),
            PlannedDays = RentalBilling.InclusiveCalendarDays(activeStart, activePlannedEnd),
            ExtraDays = 0,
            BaseAmountUsd = 400m,
            PenaltyAmountUsd = 0m,
            TotalAmountUsd = 400m,
            Notes = "Acompte démo — location en cours.",
            IssuedByUserId = cashier.Id
        });
        db.Rentals.Add(rentalActive);

        // Clôturée à temps, soldée (acompte couvre le net)
        var r2Start = today.AddDays(-14);
        var r2Planned = today.AddDays(-10);
        var r2Actual = r2Planned;
        var (r2PlannedDays, r2Extra, r2Base, r2Pen, r2Total) =
            RentalBilling.Compute(r2Start, r2Planned, r2Actual, minivanCat.DailyRateUsd);
        var r2Acompte = r2Total;
        var r2Net = 0m;
        var rentalPaid = BuildCompletedRental(transkin, vMini, cashier.Id, r2Start, r2Planned, r2Actual,
            minivanCat.DailyRateUsd, r2PlannedDays, r2Extra, r2Base, r2Pen, r2Total, r2Acompte, r2Net,
            today.AddDays(-9), cashier.Id);
        db.Rentals.Add(rentalPaid);

        // Clôturée en retard, dette ouverte
        var r3Start = today.AddDays(-12);
        var r3Planned = today.AddDays(-8);
        var r3Actual = today.AddDays(-5);
        var (r3Pd, r3Ex, r3Base, r3Pen, r3Tot) =
            RentalBilling.Compute(r3Start, r3Planned, r3Actual, jeepCat.DailyRateUsd);
        var r3Acompte = 300m;
        var r3Net = Math.Max(0m, r3Tot - r3Acompte);
        var rentalDebt = BuildCompletedRental(marie, vJeep2, cashier.Id, r3Start, r3Planned, r3Actual,
            jeepCat.DailyRateUsd, r3Pd, r3Ex, r3Base, r3Pen, r3Tot, r3Acompte, r3Net,
            today.AddDays(-5), cashier.Id);
        var fin3 = rentalDebt.Invoices.First(i => i.Kind == InvoiceKind.Finale);
        if (r3Net > 0m)
        {
            db.Debts.Add(new Debt
            {
                Rental = rentalDebt,
                FinalInvoice = fin3,
                InitialAmountUsd = r3Net,
                BalanceUsd = r3Net,
                OpenedAt = fin3.IssuedAt
            });
        }

        db.Rentals.Add(rentalDebt);

        // Clôturée avec dette partiellement réglée
        var r4Start = today.AddDays(-20);
        var r4Planned = today.AddDays(-15);
        var r4Actual = today.AddDays(-13);
        var (r4Pd, r4Ex, r4Base, r4Pen, r4Tot) =
            RentalBilling.Compute(r4Start, r4Planned, r4Actual, minivanCat.DailyRateUsd);
        var r4Acompte = 200m;
        var r4Net = Math.Max(0m, r4Tot - r4Acompte);
        var rentalPartial = BuildCompletedRental(jean, vJeep1, admin.Id, r4Start, r4Planned, r4Actual,
            minivanCat.DailyRateUsd, r4Pd, r4Ex, r4Base, r4Pen, r4Tot, r4Acompte, r4Net,
            today.AddDays(-13), admin.Id);
        var fin4 = rentalPartial.Invoices.First(i => i.Kind == InvoiceKind.Finale);
        var payPartial = Math.Min(150m, r4Net);
        var balanceAfter = r4Net - payPartial;
        if (r4Net > 0m)
        {
            var debt4 = new Debt
            {
                Rental = rentalPartial,
                FinalInvoice = fin4,
                InitialAmountUsd = r4Net,
                BalanceUsd = balanceAfter,
                OpenedAt = fin4.IssuedAt,
                SettledAt = balanceAfter <= 0m ? fin4.IssuedAt.AddDays(2) : null
            };
            db.Debts.Add(debt4);
            if (payPartial > 0m)
            {
                rentalPartial.Invoices.Add(new Invoice
                {
                    Kind = InvoiceKind.ReglementDette,
                    IssuedAt = fin4.IssuedAt.AddDays(2),
                    PlannedDays = 0,
                    ExtraDays = 0,
                    BaseAmountUsd = 0m,
                    PenaltyAmountUsd = 0m,
                    TotalAmountUsd = payPartial,
                    Notes = "Règlement dette démo (partiel).",
                    IssuedByUserId = cashier.Id
                });
            }
        }

        db.Rentals.Add(rentalPartial);

        await db.SaveChangesAsync(ct);

        return
            "Données de démonstration créées :\n" +
            "• 3 clients [Démo]\n" +
            "• 3 véhicules (plaque DEMO-*)\n" +
            "• 1 location active avec acompte\n" +
            "• 3 locations clôturées (soldée, dette ouverte, dette partielle)\n\n" +
            "Consultez Tableau de bord, Locations, Factures, Dettes et Rapports.";
    }

    private static Rental BuildCompletedRental(
        Client client,
        Vehicle vehicle,
        int createdByUserId,
        DateTime start,
        DateTime plannedEnd,
        DateTime actualEnd,
        decimal dailyRate,
        int plannedDays,
        int extraDays,
        decimal baseAmt,
        decimal penalty,
        decimal contractTotal,
        decimal acompteAmount,
        decimal finalNet,
        DateTime closedLocalDate,
        int invoiceIssuerId)
    {
        var issuedFinale = closedLocalDate.Date.AddHours(16).ToUniversalTime();
        var issuedAcompte = start.Date.AddHours(9).ToUniversalTime();

        var rental = new Rental
        {
            ClientId = client.Id,
            VehicleId = vehicle.Id,
            StartDate = start,
            PlannedEndDate = plannedEnd,
            ActualEndDate = actualEnd,
            DailyRateUsd = dailyRate,
            Status = RentalStatus.Completed,
            CreatedByUserId = createdByUserId
        };

        if (acompteAmount > 0m)
        {
            rental.Invoices.Add(new Invoice
            {
                Kind = InvoiceKind.Acompte,
                IssuedAt = issuedAcompte,
                PlannedDays = plannedDays,
                ExtraDays = 0,
                BaseAmountUsd = acompteAmount,
                PenaltyAmountUsd = 0m,
                TotalAmountUsd = acompteAmount,
                Notes = "Acompte démo.",
                IssuedByUserId = invoiceIssuerId
            });
        }

        rental.Invoices.Add(new Invoice
        {
            Kind = InvoiceKind.Finale,
            IssuedAt = issuedFinale,
            PlannedDays = plannedDays,
            ExtraDays = extraDays,
            BaseAmountUsd = baseAmt,
            PenaltyAmountUsd = penalty,
            TotalAmountUsd = finalNet,
            Notes =
                $"Facture finale démo. Total contractuel {contractTotal:N2} $, acomptes {acompteAmount:N2} $, net {finalNet:N2} $.",
            IssuedByUserId = invoiceIssuerId
        });

        return rental;
    }
}
