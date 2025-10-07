using CarDealer.Api.Data;
using CarDealer.Api.Models;
using CarDealer.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

namespace CarDealer.Api;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Swagger + Bearer
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo { Title = "CarDealer API", Version = "v1" });
            var scheme = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Enter: Bearer {token}",
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            };
            o.AddSecurityDefinition("Bearer", scheme);
            o.AddSecurityRequirement(new OpenApiSecurityRequirement { { scheme, Array.Empty<string>() } });
        });

        // DbContext (SQLite)
        var conn = builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=car_dealer.db";
        builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(conn));

        // Identity
        builder.Services.AddIdentityCore<ApplicationUser>(o =>
        {
            o.Password.RequireDigit = false;
            o.Password.RequireUppercase = false;
            o.Password.RequireLowercase = false;
            o.Password.RequireNonAlphanumeric = false;
            o.Password.RequiredLength = 6;
        })
        .AddRoles<IdentityRole>()
        .AddEntityFrameworkStores<ApplicationDbContext>();

        // JWT
        var jwtKey = builder.Configuration["Jwt:Key"] ?? "CHANGE_ME_TO_LONG_RANDOM_SECRET_32+_CHARS";
        var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "CarDealer";
        var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "CarDealer";

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtIssuer,
                    ValidAudience = jwtAudience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
                };
            });
        builder.Services.AddAuthorization();

        // Token service
        builder.Services.AddScoped<JwtTokenService>();

        // ProblemDetails + Rate Limiting
        builder.Services.AddProblemDetails();
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var key = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 100, // 100 req/min/IP
                    Window = TimeSpan.FromMinutes(1),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0
                });
            });
        });

        var app = builder.Build();

        app.UseSwagger();
        app.UseSwaggerUI();

        // Unified errors + Rate limiting
        app.UseExceptionHandler();
        app.UseRateLimiter();

        app.UseAuthentication();
        app.UseAuthorization();

        // --- Health ---
        app.MapGet("/health", () => Results.Ok(new { status = "ok", utc = DateTime.UtcNow }))
           .WithTags("System");

        // --- AUTH ---
        app.MapPost("/auth/register", async (RegisterRequest req, UserManager<ApplicationUser> userMgr) =>
        {
            if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
                return Results.BadRequest(new { error = "Email and Password are required" });

            var exists = await userMgr.FindByEmailAsync(req.Email);
            if (exists != null)
                return Results.BadRequest(new { error = "Email already registered" });

            var user = new ApplicationUser { UserName = req.Email, Email = req.Email, EmailConfirmed = true };
            var create = await userMgr.CreateAsync(user, req.Password);
            if (!create.Succeeded)
                return Results.BadRequest(new { error = string.Join(";", create.Errors.Select(e => e.Description)) });

            await userMgr.AddToRoleAsync(user, "Customer");
            return Results.Created($"/users/{user.Id}", new { user.Id, user.Email });
        })
        .WithTags("Auth")
        .AllowAnonymous();

        app.MapPost("/auth/login", async (LoginRequest req, UserManager<ApplicationUser> userMgr, JwtTokenService tokenSvc, IConfiguration config) =>
        {
            var user = await userMgr.FindByEmailAsync(req.Email);
            if (user == null) return Results.Unauthorized();
            if (!await userMgr.CheckPasswordAsync(user, req.Password)) return Results.Unauthorized();

            var roles = await userMgr.GetRolesAsync(user);
            var token = tokenSvc.CreateToken(user, roles);
            var minutes = int.TryParse(config["Jwt:ExpiresMinutes"], out var m) ? m : 60;

            return Results.Ok(new AuthResponse
            {
                Token = token,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(minutes),
                Roles = roles.ToArray()
            });
        })
        .WithTags("Auth")
        .AllowAnonymous();

        // --- VEHICLES ---
        app.MapGet("/vehicles", async (
            string? make,
            string? model,
            int? minYear,
            int? maxYear,
            decimal? minPrice,
            decimal? maxPrice,
            string? sort,
            int page,
            int pageSize,
            ApplicationDbContext db) =>
        {
            var query = db.Vehicles.AsQueryable();
            if (!string.IsNullOrWhiteSpace(make)) query = query.Where(v => v.Make.Contains(make));
            if (!string.IsNullOrWhiteSpace(model)) query = query.Where(v => v.Model.Contains(model));
            if (minYear.HasValue) query = query.Where(v => v.Year >= minYear.Value);
            if (maxYear.HasValue) query = query.Where(v => v.Year <= maxYear.Value);
            if (minPrice.HasValue) query = query.Where(v => v.Price >= minPrice.Value);
            if (maxPrice.HasValue) query = query.Where(v => v.Price <= maxPrice.Value);
            query = sort?.ToLower() switch
            {
                "priceasc" => query.OrderBy(v => v.Price),
                "pricedesc" => query.OrderByDescending(v => v.Price),
                "yearasc" => query.OrderBy(v => v.Year),
                "yeardesc" => query.OrderByDescending(v => v.Year),
                _ => query.OrderBy(v => v.Id)
            };
            var p = page <= 0 ? 1 : page;
            var s = (pageSize <= 0 || pageSize > 100) ? 10 : pageSize;
            var total = await query.CountAsync();
            var items = await query.Skip((p - 1) * s).Take(s)
                .Select(v => new VehicleResponse(v.Id, v.Make, v.Model, v.Year, v.Price, v.Status))
                .ToListAsync();
            return Results.Ok(new { items, total, page = p, pageSize = s });
        })
        .WithTags("Vehicles")
        .AllowAnonymous();

        app.MapGet("/vehicles/{id:int}", async (int id, ApplicationDbContext db) =>
        {
            var v = await db.Vehicles.FindAsync(id);
            if (v == null) return Results.NotFound();
            return Results.Ok(new VehicleResponse(v.Id, v.Make, v.Model, v.Year, v.Price, v.Status));
        })
        .WithTags("Vehicles")
        .AllowAnonymous();

        app.MapPost("/vehicles", async (VehicleCreateUpdateRequest req, ApplicationDbContext db) =>
        {
            var v = new Vehicle
            {
                Make = req.Make.Trim(),
                Model = req.Model.Trim(),
                Year = req.Year,
                Price = req.Price,
                Status = req.Status
            };
            db.Vehicles.Add(v);
            await db.SaveChangesAsync();
            var dto = new VehicleResponse(v.Id, v.Make, v.Model, v.Year, v.Price, v.Status);
            return Results.Created($"/vehicles/{v.Id}", dto);
        })
        .WithTags("Vehicles")
        .RequireAuthorization(new AuthorizeAttribute { Roles = "Admin" });

        app.MapPut("/vehicles/{id:int}", async (int id, VehicleCreateUpdateRequest req, ApplicationDbContext db) =>
        {
            var v = await db.Vehicles.FindAsync(id);
            if (v == null) return Results.NotFound();
            v.Make = req.Make.Trim();
            v.Model = req.Model.Trim();
            v.Year = req.Year;
            v.Price = req.Price;
            v.Status = req.Status;
            await db.SaveChangesAsync();
            var dto = new VehicleResponse(v.Id, v.Make, v.Model, v.Year, v.Price, v.Status);
            return Results.Ok(dto);
        })
        .WithTags("Vehicles")
        .RequireAuthorization(new AuthorizeAttribute { Roles = "Admin" });

        // --- PURCHASES ---
        app.MapPost("/purchases", async (PurchaseCreateRequest req, ApplicationDbContext db, HttpContext http) =>
        {
            var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? http.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            if (string.IsNullOrWhiteSpace(userId)) return Results.Unauthorized();
            var vehicle = await db.Vehicles.FindAsync(req.VehicleId);
            if (vehicle == null) return Results.NotFound(new { error = "Vehicle not found" });
            if (vehicle.Status != VehicleStatus.Available) return Results.Conflict(new { error = "Vehicle not available" });
            var already = await db.Purchases.AnyAsync(p => p.VehicleId == req.VehicleId && p.CustomerId == userId && p.Status == PurchaseStatus.Requested);
            if (already) return Results.Conflict(new { error = "Purchase already requested" });
            var purchase = new Purchase { VehicleId = vehicle.Id, CustomerId = userId, PriceAtPurchase = vehicle.Price, Status = PurchaseStatus.Requested, CreatedAt = DateTime.UtcNow };
            db.Purchases.Add(purchase);
            await db.SaveChangesAsync();
            var dto = new PurchaseResponse(purchase.Id, vehicle.Id, vehicle.Make, vehicle.Model, vehicle.Year, purchase.PriceAtPurchase, purchase.Status, purchase.CreatedAt);
            return Results.Created($"/purchases/{purchase.Id}", dto);
        })
        .WithTags("Purchases")
        .RequireAuthorization(new AuthorizeAttribute { Roles = "Customer" });

        app.MapGet("/purchases/mine", async (ApplicationDbContext db, HttpContext http) =>
        {
            var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? http.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            if (string.IsNullOrWhiteSpace(userId)) return Results.Unauthorized();
            var rows = await db.Purchases.Include(p => p.Vehicle).Where(p => p.CustomerId == userId)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new PurchaseResponse(p.Id, p.VehicleId, p.Vehicle!.Make, p.Vehicle.Model, p.Vehicle.Year, p.PriceAtPurchase, p.Status, p.CreatedAt))
                .ToListAsync();
            return Results.Ok(rows);
        })
        .WithTags("Purchases")
        .RequireAuthorization(new AuthorizeAttribute { Roles = "Customer" });

        app.MapPost("/purchases/{id:int}/complete", async (int id, ApplicationDbContext db) =>
        {
            var pch = await db.Purchases.Include(x => x.Vehicle).FirstOrDefaultAsync(x => x.Id == id);
            if (pch == null) return Results.NotFound();
            if (pch.Status != PurchaseStatus.Requested) return Results.Conflict(new { error = "Purchase not in requested state" });
            if (pch.Vehicle == null) return Results.BadRequest(new { error = "Vehicle missing" });
            if (pch.Vehicle.Status != VehicleStatus.Available) return Results.Conflict(new { error = "Vehicle not available" });
            pch.Status = PurchaseStatus.Completed;
            pch.PriceAtPurchase = pch.Vehicle.Price;
            pch.Vehicle.Status = VehicleStatus.Sold;
            await db.SaveChangesAsync();
            var dto = new PurchaseResponse(pch.Id, pch.VehicleId, pch.Vehicle.Make, pch.Vehicle.Model, pch.Vehicle.Year, pch.PriceAtPurchase, pch.Status, pch.CreatedAt);
            return Results.Ok(dto);
        })
        .WithTags("Purchases")
        .RequireAuthorization(new AuthorizeAttribute { Roles = "Admin" });

        // --- CUSTOMERS (ADMIN) ---
        app.MapGet("/customers", async (int page, int pageSize, string? email, ApplicationDbContext db) =>
        {
            var p = page <= 0 ? 1 : page;
            var s = (pageSize <= 0 || pageSize > 100) ? 10 : pageSize;
            var customerRoleId = await db.Roles.Where(r => r.Name == "Customer").Select(r => r.Id).FirstOrDefaultAsync();
            if (string.IsNullOrEmpty(customerRoleId))
                return Results.Ok(new { items = Array.Empty<CustomerResponse>(), total = 0, page = p, pageSize = s });
            var query = from u in db.Users
                        join ur in db.UserRoles on u.Id equals ur.UserId
                        where ur.RoleId == customerRoleId
                        select new CustomerResponse(u.Id, u.Email ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(email)) query = query.Where(c => c.Email.Contains(email));
            var total = await query.CountAsync();
            var items = await query.OrderBy(c => c.Email).Skip((p - 1) * s).Take(s).ToListAsync();
            return Results.Ok(new { items, total, page = p, pageSize = s });
        })
        .WithTags("Customers")
        .RequireAuthorization(new AuthorizeAttribute { Roles = "Admin" });

        // Seed
        await DbSeeder.SeedAsync(app.Services);

        app.Run();
    }
}