using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pos.Api.Data;

namespace Pos.Api.Controllers;

// Matches the { success, message, data } envelope expected by the storefront Angular pages.
public sealed class ApiEnvelope<T>
{
    public bool success { get; set; } = true;
    public string message { get; set; } = "ok";
    public T data { get; set; } = default!;
}

public sealed class StoreCategory
{
    public int id { get; set; }
    public string slug { get; set; } = "";
    public string icon { get; set; } = "";
    public string name_en { get; set; } = "";
    public string name_ar { get; set; } = "";
    public string name_ml { get; set; } = "";
    public string name_ta { get; set; } = "";
    public string desc_en { get; set; } = "";
    public string desc_ar { get; set; } = "";
    public string image { get; set; } = "";
}

public sealed class StoreProduct
{
    public int id { get; set; }
    public int category_id { get; set; }
    public decimal price { get; set; }
    public string unit { get; set; } = "each";
    public string icon { get; set; } = "";
    public string image { get; set; } = "";
    public string brand { get; set; } = "";
    public string origin { get; set; } = "";
    public string? badge { get; set; }
    public string name_en { get; set; } = "";
    public string name_ar { get; set; } = "";
    public string name_ml { get; set; } = "";
    public string name_ta { get; set; } = "";
    public string desc_en { get; set; } = "";
    public string desc_ar { get; set; } = "";
}

/// <summary>
/// Storefront (showcase) API. Serves the legacy static catalogue content from
/// Data/storefront.json, but derives products and categories from the live
/// PosDb database so the web shop and the POS show the same 50 products.
/// The POS keeps using the raw /api/products endpoint.
/// </summary>
[ApiController]
[Route("api/storefront")]
public class StorefrontController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly JsonElement _static;

    public StorefrontController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        var path = Path.Combine(env.ContentRootPath, "Data", "storefront.json");
        _static = JsonDocument.Parse(System.IO.File.ReadAllText(path)).RootElement.Clone();
    }

    private static ApiEnvelope<T> Wrap<T>(T data) => new() { data = data };

    private IActionResult FromStatic(string key)
    {
        JsonElement element;
        if (key == "brand.values")
        {
            element = _static.GetProperty("brand").GetProperty("values");
        }
        else if (!_static.TryGetProperty(key, out element))
        {
            return NotFound(new ApiEnvelope<object?> { success = false, message = "not_found", data = null });
        }

        return Ok(Wrap(element));
    }

    private async Task<List<string>> CategoryNamesAsync()
    {
        var names = await _db.Products.AsNoTracking()
            .Where(p => p.Active)
            .Select(p => p.CategoryId)
            .Distinct()
            .ToListAsync();
        return names.Where(n => !string.IsNullOrWhiteSpace(n))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string Slug(string value) =>
        System.Text.RegularExpressions.Regex.Replace(value.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');

    private static string IconFor(string? category)
    {
        var c = (category ?? "").ToLowerInvariant();
        if (c.Contains("dairy")) return "🥛";
        if (c.Contains("bakery")) return "🍞";
        if (c.Contains("frozen")) return "🍦";
        if (c.Contains("produce") || c.Contains("fruit") || c.Contains("vegetable")) return "🥬";
        if (c.Contains("meat") || c.Contains("seafood")) return "🥩";
        if (c.Contains("beverage") || c.Contains("juice") || c.Contains("water")) return "🧃";
        if (c.Contains("snack")) return "🍪";
        if (c.Contains("pantry") || c.Contains("rice")) return "🍚";
        if (c.Contains("household") || c.Contains("clean")) return "🧼";
        return "🛒";
    }

    // The storefront model uses numeric ids; POS product ids are GUIDs and the
    // SKUs look like GRC-033, so derive a stable number from the SKU suffix.
    private static int NumericId(string sku, string id)
    {
        var suffix = new string((sku ?? "").Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
        if (int.TryParse(suffix, out var n) && n > 0) return n;
        var hash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(id));
        return (int)(BitConverter.ToUInt32(hash, 0) % 1_000_000) + 1;
    }

    private async Task<List<StoreProduct>> BuildProductsAsync()
    {
        var categories = await CategoryNamesAsync();
        var categoryIds = categories.Select((name, i) => (name, id: i + 1))
            .ToDictionary(x => x.name, x => x.id, StringComparer.OrdinalIgnoreCase);

        var rows = await _db.Products.AsNoTracking()
            .Where(p => p.Active)
            .Select(p => new
            {
                p.Id,
                p.Sku,
                p.Name,
                p.CategoryId,
                Sell = p.Price.Sell,
                p.ImageUrl
            })
            .ToListAsync();

        var barcodes = await _db.ProductBarcodes.AsNoTracking()
            .Select(b => new { b.ProductId, b.UnitName })
            .ToListAsync();
        var units = barcodes
            .GroupBy(b => b.ProductId)
            .ToDictionary(g => g.Key, g => g.First().UnitName ?? "each");

        return rows.Select(p => new StoreProduct
        {
            id = NumericId(p.Sku, p.Id),
            category_id = categoryIds.TryGetValue(p.CategoryId, out var c) ? c : 1,
            price = p.Sell,
            unit = units.TryGetValue(p.Id, out var u) && !string.IsNullOrWhiteSpace(u) ? u : "each",
            icon = IconFor(p.CategoryId),
            image = p.ImageUrl ?? "",
            name_en = p.Name,
            name_ar = p.Name,
            name_ml = p.Name,
            name_ta = p.Name,
            desc_en = "",
            desc_ar = "",
            brand = "",
            origin = "",
            badge = null
        }).OrderBy(p => p.id).ToList();
    }

    // ---- Live data from PosDb ----
    [HttpGet("products")]
    public async Task<IActionResult> Products() => Ok(Wrap(await BuildProductsAsync()));

    [HttpGet("products/{id:int}")]
    public async Task<IActionResult> ProductById(int id)
    {
        var product = (await BuildProductsAsync()).FirstOrDefault(p => p.id == id);
        return product is null
            ? NotFound(new ApiEnvelope<object?> { success = false, message = "not_found", data = null })
            : Ok(Wrap(product));
    }

    [HttpGet("categories")]
    public async Task<IActionResult> Categories()
    {
        var data = (await CategoryNamesAsync()).Select((name, i) => new StoreCategory
        {
            id = i + 1,
            slug = Slug(name),
            icon = IconFor(name),
            name_en = name,
            name_ar = name,
            name_ml = name,
            name_ta = name,
            desc_en = name,
            desc_ar = name
        }).ToList();
        return Ok(Wrap(data));
    }

    // ---- Static catalogue content ported from the legacy dummy.php ----
    [HttpGet("regions")] public IActionResult Regions() => FromStatic("regions");
    [HttpGet("languages")] public IActionResult Languages() => FromStatic("languages");
    [HttpGet("sections")] public IActionResult Sections() => FromStatic("sections");
    [HttpGet("brand-values")] public IActionResult BrandValues() => FromStatic("brand.values");
    [HttpGet("brands")] public IActionResult Brands() => FromStatic("brands");
    [HttpGet("store-locations")] public IActionResult StoreLocations() => FromStatic("store_locations");
    [HttpGet("delivery-options")] public IActionResult DeliveryOptions() => FromStatic("delivery_options");
    [HttpGet("offers")] public IActionResult Offers() => FromStatic("offers");
    [HttpGet("user/profile")] public IActionResult UserProfile() => FromStatic("user");
    [HttpGet("testimonials")] public IActionResult Testimonials() => FromStatic("testimonials");
    [HttpGet("faq")] public IActionResult Faq() => FromStatic("faq");
    [HttpGet("team-members")] public IActionResult TeamMembers() => FromStatic("team_members");
    [HttpGet("news")] public IActionResult News() => FromStatic("news");
    [HttpGet("promo-banners")] public IActionResult PromoBanners() => FromStatic("promo_banners");
}
