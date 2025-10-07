using CarDealer.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CarDealer.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        var db = provider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        var roleMgr = provider.GetRequiredService<RoleManager<IdentityRole>>();
        var userMgr = provider.GetRequiredService<UserManager<ApplicationUser>>();

        // Roles
        var roles = new[] { "Admin", "Customer" };
        foreach (var r in roles)
        {
            if (!await roleMgr.RoleExistsAsync(r))
                await roleMgr.CreateAsync(new IdentityRole(r));
        }

        // Admin
        const string adminEmail = "admin@dealer.test";
        const string adminPassword = "Admin123";
        var admin = await userMgr.FindByEmailAsync(adminEmail);
        if (admin == null)
        {
            admin = new ApplicationUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
            await userMgr.CreateAsync(admin, adminPassword);
            await userMgr.AddToRoleAsync(admin, "Admin");
        }

        // Customer
        const string custEmail = "customer@dealer.test";
        const string custPassword = "Customer123";
        var customer = await userMgr.FindByEmailAsync(custEmail);
        if (customer == null)
        {
            customer = new ApplicationUser { UserName = custEmail, Email = custEmail, EmailConfirmed = true };
            await userMgr.CreateAsync(customer, custPassword);
            await userMgr.AddToRoleAsync(customer, "Customer");
        }

        // Vehicles
        if (!await db.Vehicles.AnyAsync())
        {
            db.Vehicles.AddRange(new[]
            {
                new Vehicle { Make = "Toyota", Model = "Camry", Year = 2021, Price = 90000, Status = VehicleStatus.Available },
                new Vehicle { Make = "Honda",  Model = "Civic", Year = 2020, Price = 75000, Status = VehicleStatus.Available },
                new Vehicle { Make = "Ford",   Model = "Mustang", Year = 2019, Price = 130000, Status = VehicleStatus.Available },
                new Vehicle { Make = "Hyundai",Model = "Elantra", Year = 2022, Price = 82000, Status = VehicleStatus.Available },
                new Vehicle { Make = "BMW",    Model = "320i",   Year = 2018, Price = 145000, Status = VehicleStatus.Available },
                new Vehicle { Make = "Mercedes",Model="C200",    Year = 2019, Price = 165000, Status = VehicleStatus.Available },
                new Vehicle { Make = "Kia",    Model = "Sportage",Year= 2022, Price = 98000, Status = VehicleStatus.Available },
                new Vehicle { Make = "Nissan", Model = "Altima", Year = 2021, Price = 88000, Status = VehicleStatus.Available },
                new Vehicle { Make = "Chevrolet", Model = "Malibu", Year = 2020, Price = 84000, Status = VehicleStatus.Available },
                new Vehicle { Make = "Audi",   Model = "A4",     Year = 2017, Price = 138000, Status = VehicleStatus.Available }
            });
            await db.SaveChangesAsync();
        }
    }
}
