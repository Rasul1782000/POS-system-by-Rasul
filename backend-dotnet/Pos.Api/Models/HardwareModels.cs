namespace Pos.Api.Models;

public class ReceiptSettings
{
    public string StoreName { get; set; } = "Bab Al Awir Supermarket";
    public string StoreAddress { get; set; } = "Dubai, UAE";
    public string Phone { get; set; } = "";
    public string Footer { get; set; } = "Thank you for shopping!";
    public string Currency { get; set; } = "AED";
    public decimal VatRate { get; set; } = 0.05m;
}

public class PrinterSettings
{
    
    public string PrinterName { get; set; } = "";
    public int PaperWidthChars { get; set; } = 42; 
    public bool AutoPrintOnCheckout { get; set; } = true;
    public bool AutoOpenCashDrawerOnCash { get; set; } = true;
    
    public int DrawerPin { get; set; } = 0;
}

public class HardwareSettings
{
    public PrinterSettings Printer { get; set; } = new();
    public ReceiptSettings Receipt { get; set; } = new();
}

public class HardwareStatusDto
{
    public bool PrinterConfigured { get; set; }
    public string PrinterName { get; set; } = "";
    public bool CashDrawerEnabled { get; set; }
    public string Message { get; set; } = "";
}

public class PrintReceiptRequest
{
    public string BillId { get; set; } = string.Empty;
    public bool OpenCashDrawer { get; set; }
}
