namespace Pos.Api.Models;

/// <summary>
/// Grocery product row returned to the POS grid. Includes the primary barcode and its
/// unit of measure (kg, L, each, ...) so the shelf label matches what the scanner reads.
/// </summary>
public class ProductListItemDto
{
    public string Id { get; set; } = string.Empty;
    public string StoreId { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public Price Price { get; set; } = new();
    public Stock Stock { get; set; } = new();
    public bool Active { get; set; }
    public bool AllowNegativeStock { get; set; }
    public List<string> Variants { get; set; } = [];
    public string Barcode { get; set; } = string.Empty;
    public string UnitName { get; set; } = "Each";
    public int PackMultiplier { get; set; } = 1;
    public string ImageUrl { get; set; } = string.Empty;
}

public class ScanItemResponseDto
{
    public string Status { get; set; } = string.Empty;
    public string ScannedCode { get; set; } = string.Empty;
    public ScanItemDto? Item { get; set; }
    public List<string> Warnings { get; set; } = [];
    public List<VariantOptionDto> Variants { get; set; } = [];
    public decimal? LineTotal { get; set; }
}

public class ScanItemDto
{
    public string ProductId { get; set; } = string.Empty;
    public string? VariantId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string UnitName { get; set; } = "Each";
    public int PackMultiplier { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal TaxRate { get; set; } = 0.05m;
    public bool TaxInclusive { get; set; } = true;
    public int StockQuantity { get; set; }
    public int StockThreshold { get; set; }
    public bool IsLowStock { get; set; }
    public bool AllowNegativeStock { get; set; }
}

public class VariantOptionDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class CheckoutRequest
{
    public string? StoreId { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    public decimal Discount { get; set; }
    public List<CheckoutLineDto> Lines { get; set; } = [];
}

public class CheckoutLineDto
{
    public string ProductId { get; set; } = string.Empty;
    public string? VariantId { get; set; }
    public int Quantity { get; set; }
    public int PackMultiplier { get; set; } = 1;
    public decimal UnitPrice { get; set; }
}

public class CheckoutResponseDto
{
    public string BillId { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal Tax { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public string QrPayload { get; set; } = string.Empty;
    public string? QrDataUri { get; set; }
}
