using Microsoft.EntityFrameworkCore;
using Pos.Api.Controllers;
using Pos.Api.Data;
using Pos.Api.Models;

namespace Pos.Api.Services;

/// <summary>
/// Seeds a default admin user and a minimal grocery catalogue.
/// Uses EnsureCreated for this desktop/dev setup (no dotnet-ef migrations required).
/// </summary>
public class DataSeeder : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DataSeeder> _logger;

    public DataSeeder(IServiceProvider serviceProvider, ILogger<DataSeeder> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await context.Database.EnsureCreatedAsync(cancellationToken);

        var admin = await context.Users.FirstOrDefaultAsync(u => u.Email == "admin@supermarket.com", cancellationToken);
        if (admin == null)
        {
            context.Users.Add(new User
            {
                Email = "admin@supermarket.com",
                PasswordHash = AuthController.HashPassword("Admin123!"),
                Role = "Admin",
                Name = "Store Manager"
            });
            await context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Admin user seeded (admin@supermarket.com / Admin123!).");
        }
        else if (!admin.PasswordHash.StartsWith("sha256$", StringComparison.Ordinal))
        {
            // Upgrade old plaintext seed to hashed password.
            admin.PasswordHash = AuthController.HashPassword("Admin123!");
            await context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Admin password upgraded to hashed format.");
        }

        if (!await context.Products.AnyAsync(cancellationToken))
        {
            var seeds = new[]
            {
                new { Sku = "GRC-001", Name = "Full Cream Milk 1 L", Category = "Dairy & Eggs", Sell = 5.50m, Cost = 3.20m, Quantity = 60, Threshold = 12, ImageUrl = "/images/products/GRC-001.jpg" },
                new { Sku = "GRC-002", Name = "Low Fat Milk 1 L", Category = "Dairy & Eggs", Sell = 5.75m, Cost = 3.40m, Quantity = 42, Threshold = 10, ImageUrl = "/images/products/GRC-002.jpg" },
                new { Sku = "GRC-003", Name = "Greek Yogurt 500 g", Category = "Dairy & Eggs", Sell = 8.50m, Cost = 4.80m, Quantity = 36, Threshold = 8, ImageUrl = "/images/products/GRC-003.jpg" },
            };

            foreach (var s in seeds)
            {
                var product = new Product
                {
                    StoreId = "default",
                    Sku = s.Sku,
                    Name = s.Name,
                    CategoryId = s.Category,
                    Price = new Price { Sell = s.Sell, Cost = s.Cost },
                    Stock = new Stock { Quantity = s.Quantity, Threshold = s.Threshold },
                    Active = true,
                    AllowNegativeStock = false,
                    ImageUrl = s.ImageUrl
                };
                context.Products.Add(product);
                context.ProductBarcodes.Add(new ProductBarcode
                {
                    StoreId = "default",
                    Barcode = s.Sku,
                    ProductId = product.Id,
                    UnitName = "Each",
                    PackMultiplier = 1
                });
            }

            await context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Minimal grocery catalogue seeded.");
        }

        // Ensure every product has at least one barcode entry (missing-part repair for older DBs).
        var productsMissingBarcode = await context.Products
            .AsNoTracking()
            .Where(p => !string.IsNullOrWhiteSpace(p.Sku))
            .Select(p => new { p.Id, p.StoreId, p.Sku })
            .ToListAsync(cancellationToken);

        var existingBarcodeKeys = (await context.ProductBarcodes
                .AsNoTracking()
                .Select(b => b.StoreId + "|" + b.Barcode)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var toAdd = new List<ProductBarcode>();
        foreach (var p in productsMissingBarcode)
        {
            var storeId = string.IsNullOrWhiteSpace(p.StoreId) ? "default" : p.StoreId.Trim();
            var sku = p.Sku.Trim().ToUpperInvariant();
            var key = storeId + "|" + sku;
            if (existingBarcodeKeys.Contains(key)) continue;

            toAdd.Add(new ProductBarcode
            {
                StoreId = storeId,
                Barcode = sku,
                ProductId = p.Id,
                UnitName = "Each",
                PackMultiplier = 1
            });
            existingBarcodeKeys.Add(key);
        }

        if (toAdd.Count > 0)
        {
            context.ProductBarcodes.AddRange(toAdd);
            await context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Seeded {Count} missing product barcode(s).", toAdd.Count);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
