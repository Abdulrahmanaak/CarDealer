using CarDealer.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;


namespace CarDealer.Api.Data;


public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole, string>
{
public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
{
}


public DbSet<Vehicle> Vehicles => Set<Vehicle>();
public DbSet<Purchase> Purchases => Set<Purchase>();


protected override void OnModelCreating(ModelBuilder builder)
{
base.OnModelCreating(builder);


builder.Entity<Vehicle>(e =>
{
e.Property(x => x.Price).HasColumnType("decimal(18,2)");
});


builder.Entity<Purchase>(e =>
{
e.Property(x => x.PriceAtPurchase).HasColumnType("decimal(18,2)");
e.HasOne(p => p.Vehicle)
.WithMany()
.HasForeignKey(p => p.VehicleId)
.OnDelete(DeleteBehavior.Restrict);
});
}
}