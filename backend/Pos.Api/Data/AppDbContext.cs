using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Pos.Api.Models;

namespace Pos.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<Product> Products { get; set; }
    public DbSet<ProductBarcode> ProductBarcodes { get; set; }
    public DbSet<Bill> Bills { get; set; }
    public DbSet<BillLine> BillLines { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().OwnsOne(p => p.Price, price =>
        {
            price.Property(x => x.Sell).HasPrecision(18, 2);
            price.Property(x => x.Cost).HasPrecision(18, 2);
        });
        modelBuilder.Entity<Product>().OwnsOne(p => p.Stock);

        modelBuilder.Entity<Product>()
            .HasIndex(p => new { p.StoreId, p.Sku });

        modelBuilder.Entity<Bill>(bill =>
        {
            bill.Property(x => x.Subtotal).HasPrecision(18, 2);
            bill.Property(x => x.Tax).HasPrecision(18, 2);
            bill.Property(x => x.Discount).HasPrecision(18, 2);
            bill.Property(x => x.Total).HasPrecision(18, 2);
            bill.HasIndex(x => x.CreatedAt);
        });

        modelBuilder.Entity<BillLine>(line =>
        {
            line.Property(x => x.UnitPrice).HasPrecision(18, 2);
            line.Property(x => x.LineTotal).HasPrecision(18, 2);
        });

        modelBuilder.Entity<ProductBarcode>()
            .Property(x => x.OverrideSellPrice)
            .HasPrecision(18, 2);

        // EF Core requires a value comparer for collection conversions, otherwise
        // changes to Variants are not tracked correctly. JSON is used for new rows,
        // while legacy comma-separated values are still read correctly.
        var variantComparer = new ValueComparer<List<string>>(
            (a, b) => a != null && b != null && a.SequenceEqual(b),
            v => v == null ? 0 : v.Aggregate(0, (hash, s) => HashCode.Combine(hash, s ?? string.Empty)),
            v => v == null ? new List<string>() : v.ToList()
        );

        modelBuilder.Entity<Product>()
            .Property(p => p.Variants)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => string.IsNullOrWhiteSpace(v)
                    ? new List<string>()
                    : v.TrimStart().StartsWith('[')
                        ? JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>()
                        : v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
            )
            .Metadata.SetValueComparer(variantComparer);

        modelBuilder.Entity<ProductBarcode>()
            .HasIndex(b => new { b.StoreId, b.Barcode })
            .IsUnique();

        modelBuilder.Entity<ProductBarcode>()
            .HasIndex(b => b.ProductId);

        modelBuilder.Entity<ProductBarcode>()
            .HasOne(b => b.Product)
            .WithMany()
            .HasForeignKey(b => b.ProductId);

        modelBuilder.Entity<BillLine>()
            .HasOne(l => l.Bill)
            .WithMany(b => b.Lines)
            .HasForeignKey(l => l.BillId);

        base.OnModelCreating(modelBuilder);
    }
}
