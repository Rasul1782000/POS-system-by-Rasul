namespace Pos.Api.Models;

/// <summary>
/// Indexed lookup table for every sellable barcode / SKU / variant code.
/// Barcodes are normalised (Trim + UpperInvariant) on both write and read.
/// </summary>
public class ProductBarcode
{
    public int Id { get; set; }
    public string StoreId { get; set; } = "default";
    public string Barcode { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public string? VariantId { get; set; }
    public string UnitName { get; set; } = "Each";
    public int PackMultiplier { get; set; } = 1;
    public decimal? OverrideSellPrice { get; set; }

    public Product Product { get; set; } = null!;
}

public class Bill
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string StoreId { get; set; } = "default";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public decimal Subtotal { get; set; }
    public decimal Tax { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    public string QrPayload { get; set; } = string.Empty;
    public string? QrDataUri { get; set; }
    public List<BillLine> Lines { get; set; } = [];
}

public class BillLine
{
    public int Id { get; set; }
    public string BillId { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public Bill Bill { get; set; } = null!;
}
