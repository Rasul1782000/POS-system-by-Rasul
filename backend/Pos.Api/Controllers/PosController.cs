using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Pos.Api.Data;
using Pos.Api.Models;
using QRCoder;

namespace Pos.Api.Controllers;

[ApiController]
[Route("api/pos")]
public class PosController : ControllerBase
{
    private const decimal TaxRate = 0.05m;

    private readonly AppDbContext _db;
    private readonly IHubContext<PosHub> _hub;
    private readonly ILogger<PosController> _logger;

    public PosController(AppDbContext db, IHubContext<PosHub> hub, ILogger<PosController> logger)
    {
        _db = db;
        _hub = hub;
        _logger = logger;
    }

    [HttpGet("scan/{code}")]
    [HttpGet("items/scan/{code}")]
    public async Task<IActionResult> Scan(
        string code,
        [FromQuery] string? storeId = null,
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var rawCode = Uri.UnescapeDataString(code);
        var scannedCode = Normalize(rawCode);
        var store = Normalize(storeId ?? "default");
        var warnings = new List<string>();

        var barcode = await _db.ProductBarcodes
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Barcode == scannedCode && (b.StoreId == store || b.StoreId == "default"), cancellationToken);

        Product? product = null;
        string? variantId = barcode?.VariantId;
        var unitName = barcode?.UnitName ?? "Each";
        var packMultiplier = barcode?.PackMultiplier ?? 1;
        var barcodeValue = barcode?.Barcode ?? scannedCode;

        if (barcode != null)
        {
            product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == barcode.ProductId, cancellationToken);
        }

        if (product == null)
        {
            product = await _db.Products.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Sku.Trim().ToUpper() == scannedCode || p.Id == rawCode, cancellationToken);
            barcodeValue = product?.Sku ?? scannedCode;
        }

        if (product == null)
        {
            return StatusCode(StatusCodes.Status404NotFound, new ScanItemResponseDto
            {
                Status = "NOT_FOUND",
                ScannedCode = scannedCode,
                Warnings = ["Barcode not recognized"]
            });
        }

        if (!product.Active && !includeInactive)
        {
            return StatusCode(StatusCodes.Status409Conflict, new ScanItemResponseDto
            {
                Status = "INACTIVE_ITEM",
                ScannedCode = scannedCode,
                Item = BuildItem(product, barcodeValue, variantId, unitName, packMultiplier, product.Price.Sell),
                Warnings = ["This item is inactive/discontinued and cannot be sold."]
            });
        }

        var unitPrice = barcode?.OverrideSellPrice ?? product.Price.Sell;
        var parentSkuScanned = barcode == null && Normalize(product.Sku) == scannedCode;
        if (product.Variants.Count > 0 && parentSkuScanned && string.IsNullOrEmpty(variantId))
        {
            return Ok(new ScanItemResponseDto
            {
                Status = "SELECT_VARIANT",
                ScannedCode = scannedCode,
                Item = BuildItem(product, barcodeValue, null, unitName, packMultiplier, unitPrice),
                Variants = product.Variants.Select((v, i) => new VariantOptionDto { Id = i.ToString(), Name = v }).ToList(),
                Warnings = ["Multiple variants found. Select one before adding to cart."]
            });
        }

        if (scannedCode.StartsWith("20") && scannedCode.Length >= 7 &&
            int.TryParse(scannedCode[^5..], out var embeddedValue))
        {
            unitPrice = embeddedValue / 100m;
            return Ok(new ScanItemResponseDto
            {
                Status = "FOUND_WEIGHTED",
                ScannedCode = scannedCode,
                Item = BuildItem(product, barcodeValue, variantId, unitName, packMultiplier, unitPrice),
                LineTotal = unitPrice,
                Warnings = warnings
            });
        }

        if (product.Stock.Quantity <= 0 && !product.AllowNegativeStock)
        {
            return StatusCode(StatusCodes.Status409Conflict, new ScanItemResponseDto
            {
                Status = "OUT_OF_STOCK",
                ScannedCode = scannedCode,
                Item = BuildItem(product, barcodeValue, variantId, unitName, packMultiplier, unitPrice),
                Warnings = ["Item is out of stock."]
            });
        }

        if (product.Stock.Quantity <= product.Stock.Threshold)
        {
            warnings.Add("Low stock - only " + product.Stock.Quantity + " left.");
        }

        return Ok(new ScanItemResponseDto
        {
            Status = "FOUND",
            ScannedCode = scannedCode,
            Item = BuildItem(product, barcodeValue, variantId, unitName, packMultiplier, unitPrice),
            LineTotal = unitPrice * packMultiplier,
            Warnings = warnings
        });
    }

    [HttpPost("bills")]
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
    {
        if (request.Lines == null || request.Lines.Count == 0)
            return BadRequest("Cart is empty.");

        // Normalize/merge duplicate lines to avoid double-deduction surprises.
        var mergedLines = request.Lines
            .Where(l => !string.IsNullOrWhiteSpace(l.ProductId))
            .GroupBy(l => $"{l.ProductId}|{l.VariantId ?? ""}|{l.UnitPrice:F2}")
            .Select(g => new CheckoutLineDto
            {
                ProductId = g.Key.Split('|')[0],
                VariantId = string.IsNullOrWhiteSpace(g.First().VariantId) ? null : g.First().VariantId,
                Quantity = g.Sum(x => Math.Max(1, x.Quantity)),
                PackMultiplier = Math.Max(1, g.First().PackMultiplier),
                UnitPrice = g.First().UnitPrice
            })
            .ToList();

        // Batch-load products once to avoid N+1 queries on the request thread.
        var productIds = mergedLines.Select(l => l.ProductId).Distinct().ToList();
        var productsById = await _db.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        var bill = new Bill
        {
            StoreId = string.IsNullOrWhiteSpace(request.StoreId) ? "default" : request.StoreId.Trim(),
            PaymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod) ? "Cash" : request.PaymentMethod.Trim(),
            Discount = MoneyRules.Round(Math.Max(0, request.Discount))
        };

        var stockUpdates = new List<(string ProductId, int Quantity)>();

        foreach (var line in mergedLines)
        {
            if (!productsById.TryGetValue(line.ProductId, out var product))
            {
                await transaction.RollbackAsync(cancellationToken);
                return NotFound("Product not found: " + line.ProductId);
            }

            if (!product.Active)
            {
                await transaction.RollbackAsync(cancellationToken);
                return StatusCode(StatusCodes.Status409Conflict, "Inactive product cannot be sold: " + product.Name);
            }

            var packMultiplier = Math.Max(1, line.PackMultiplier);
            var qty = Math.Max(1, line.Quantity);
            var deduct = qty * packMultiplier;

            // Concurrency-safe stock deduction (atomic conditional update).
            int rows;
            if (product.AllowNegativeStock)
            {
                rows = await _db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE Products
SET Stock_Quantity = Stock_Quantity - {deduct}
WHERE Id = {product.Id};", cancellationToken);
            }
            else
            {
                rows = await _db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE Products
SET Stock_Quantity = Stock_Quantity - {deduct}
WHERE Id = {product.Id} AND Stock_Quantity >= {deduct};", cancellationToken);
            }

            if (rows == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return StatusCode(StatusCodes.Status409Conflict, "Insufficient stock for " + product.Name);
            }

            var newQty = await _db.Products.AsNoTracking()
                .Where(p => p.Id == product.Id)
                .Select(p => p.Stock.Quantity)
                .FirstAsync(cancellationToken);
            stockUpdates.Add((product.Id, newQty));

            var unitPrice = MoneyRules.Round(line.UnitPrice > 0 ? line.UnitPrice : product.Price.Sell);
            var lineTotal = MoneyRules.Round(unitPrice * qty);
            bill.Lines.Add(new BillLine
            {
                ProductId = product.Id,
                Name = product.Name,
                Quantity = qty,
                UnitPrice = unitPrice,
                LineTotal = lineTotal
            });
        }

        bill.Subtotal = MoneyRules.Round(bill.Lines.Sum(l => l.LineTotal));
        bill.Tax = MoneyRules.Round(bill.Subtotal * TaxRate);
        bill.Total = MoneyRules.Round(Math.Max(0, bill.Subtotal + bill.Tax - bill.Discount));

        bill.QrPayload = $"POS|{bill.Id}|{bill.Total:F2}|{bill.CreatedAt:O}";
        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(bill.QrPayload, QRCodeGenerator.ECCLevel.Q);
        using var pngQr = new PngByteQRCode(qrData);
        var png = pngQr.GetGraphic(8);
        bill.QrDataUri = "data:image/png;base64," + Convert.ToBase64String(png);

        _db.Bills.Add(bill);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        foreach (var update in stockUpdates)
        {
            await _hub.Clients.All.SendAsync("ReceiveStockUpdate", update.ProductId, update.Quantity, cancellationToken);
        }

        _logger.LogInformation("Checkout completed. Bill {BillId} Total {Total} AED", bill.Id, bill.Total);

        return Ok(new CheckoutResponseDto
        {
            BillId = bill.Id,
            Subtotal = bill.Subtotal,
            Tax = bill.Tax,
            Discount = bill.Discount,
            Total = bill.Total,
            QrPayload = bill.QrPayload,
            QrDataUri = bill.QrDataUri
        });
    }

    [HttpGet("bills")]
    public async Task<IActionResult> GetBills([FromQuery] int take = 50, CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, 200);
        var bills = await _db.Bills
            .AsNoTracking()
            .OrderByDescending(b => b.CreatedAt)
            .Take(take)
            .Select(b => new
            {
                b.Id,
                b.StoreId,
                b.CreatedAt,
                b.Subtotal,
                b.Tax,
                b.Discount,
                b.Total,
                b.PaymentMethod,
                ItemCount = b.Lines.Sum(l => l.Quantity)
            })
            .ToListAsync(cancellationToken);

        return Ok(bills);
    }

    private static ScanItemDto BuildItem(
        Product product,
        string barcode,
        string? variantId,
        string unitName,
        int packMultiplier,
        decimal unitPrice) => new()
        {
            ProductId = product.Id,
            VariantId = variantId,
            Sku = product.Sku,
            Barcode = barcode,
            Name = product.Name,
            CategoryName = product.CategoryId,
            UnitName = unitName,
            PackMultiplier = packMultiplier,
            UnitPrice = unitPrice,
            TaxRate = TaxRate,
            TaxInclusive = true,
            StockQuantity = product.Stock.Quantity,
            StockThreshold = product.Stock.Threshold,
            IsLowStock = product.Stock.Quantity <= product.Stock.Threshold,
            AllowNegativeStock = product.AllowNegativeStock
        };

    private static string Normalize(string value) => value.Trim().ToUpperInvariant();
}
