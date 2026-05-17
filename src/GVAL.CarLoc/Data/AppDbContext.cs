using GVAL.CarLoc.Models;
using Microsoft.EntityFrameworkCore;

namespace GVAL.CarLoc.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<VehicleCategory> VehicleCategories => Set<VehicleCategory>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Rental> Rentals => Set<Rental>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Debt> Debts => Set<Debt>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(e =>
        {
            e.HasIndex(x => x.Username).IsUnique();
        });

        modelBuilder.Entity<Vehicle>(e =>
        {
            e.HasIndex(x => x.LicensePlate).IsUnique();
        });

        modelBuilder.Entity<Invoice>(e => { e.HasIndex(x => x.RentalId); });

        modelBuilder.Entity<Debt>(e =>
        {
            e.HasIndex(x => x.RentalId);
            e.HasOne(x => x.Rental)
                .WithMany()
                .HasForeignKey(x => x.RentalId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.FinalInvoice)
                .WithMany()
                .HasForeignKey(x => x.FinalInvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Rental>(e =>
        {
            e.HasMany(x => x.Invoices)
                .WithOne(x => x.Rental)
                .HasForeignKey(x => x.RentalId);
        });

        modelBuilder.Entity<CompanySettings>(e => { e.HasKey(x => x.Id); });
    }
}
