namespace Pos.Api.Models;

public class Product
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string StoreId { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    
    public Price Price { get; set; } = new();
    public Stock Stock { get; set; } = new();
    
    public bool Active { get; set; }
    public bool AllowNegativeStock { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public List<string> Variants { get; set; } = [];
}

public class Price
{
    public decimal Sell { get; set; }
    public decimal Cost { get; set; }
}

public class Stock
{
    public int Quantity { get; set; }
    public int Threshold { get; set; }
}
