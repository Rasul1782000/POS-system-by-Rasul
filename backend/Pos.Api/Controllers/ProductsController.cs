using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pos.Api.Models;
using Pos.Api.Data;
using Microsoft.AspNetCore.SignalR;

namespace Pos.Api.Controllers;

[ApiController]
[Route("api/products")]
public class ProductsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IHubContext<PosHub> _hubContext;

    public ProductsController(AppDbContext context, IHubContext<PosHub> hubContext)
    {
        _context = context;
        _hubContext = hubContext;
    }

    [HttpGet]
    public async Task<List<ProductListItemDto>> Get([FromQuery] string? storeId = null)
    {
        var store = (storeId ?? "default").Trim().ToUpperInvariant();

        // Query DB-side (no full barcode table load into memory).
        var rows = await _context.Products
            .AsNoTracking()
            .Where(p => p.StoreId.Trim().ToUpper() == store)
            .Select(p => new
            {
                Product = p,
                PrimaryBarcode = _context.ProductBarcodes
                    .AsNoTracking()
                    .Where(b => b.ProductId == p.Id && (b.StoreId.Trim().ToUpper() == store || b.StoreId.Trim().ToUpper() == "DEFAULT"))
                    .OrderByDescending(b => b.Barcode.Length)
                    .Select(b => new { b.Barcode, b.UnitName, b.PackMultiplier })
                    .FirstOrDefault()
            })
            .ToListAsync();

        return rows.Select(x => new ProductListItemDto
        {
            Id = x.Product.Id,
            StoreId = x.Product.StoreId,
            Sku = x.Product.Sku,
            Name = x.Product.Name,
            CategoryId = x.Product.CategoryId,
            Price = x.Product.Price,
            Stock = x.Product.Stock,
            Active = x.Product.Active,
            AllowNegativeStock = x.Product.AllowNegativeStock,
            Variants = x.Product.Variants,
            Barcode = x.PrimaryBarcode?.Barcode ?? x.Product.Sku,
            UnitName = x.PrimaryBarcode?.UnitName ?? "Each",
            PackMultiplier = x.PrimaryBarcode?.PackMultiplier ?? 1,
            ImageUrl = x.Product.ImageUrl
        }).ToList();
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Product>> GetById(string id)
    {
        var product = await _context.Products.FindAsync(id);
        return product is null ? NotFound() : product;
    }

    [HttpPost]
    public async Task<IActionResult> Post(Product newProduct)
    {
        newProduct.Sku = (newProduct.Sku ?? string.Empty).Trim().ToUpperInvariant();
        newProduct.StoreId = string.IsNullOrWhiteSpace(newProduct.StoreId) ? "default" : newProduct.StoreId.Trim();

        _context.Products.Add(newProduct);

        if (!string.IsNullOrWhiteSpace(newProduct.Sku) &&
            !await _context.ProductBarcodes.AnyAsync(b => b.StoreId == newProduct.StoreId && b.Barcode == newProduct.Sku))
        {
            _context.ProductBarcodes.Add(new ProductBarcode
            {
                StoreId = newProduct.StoreId,
                Barcode = newProduct.Sku,
                ProductId = newProduct.Id,
                UnitName = "Each",
                PackMultiplier = 1
            });
        }

        await _context.SaveChangesAsync();
        await _hubContext.Clients.All.SendAsync("ReceiveProductUpdate", newProduct);
        return CreatedAtAction(nameof(GetById), new { id = newProduct.Id }, newProduct);
    }
}
