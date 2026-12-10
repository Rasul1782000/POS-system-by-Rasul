using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Options;
using Pos.Api.Models;

namespace Pos.Api.Services;

public interface IPrinterService
{
    Task PrintReceiptAsync(Bill bill, bool openCashDrawer, CancellationToken cancellationToken = default);
    Task OpenCashDrawerAsync(CancellationToken cancellationToken = default);
    HardwareStatusDto GetStatus();
}

public class PrinterService : IPrinterService
{
    private readonly IOptionsMonitor<HardwareSettings> _settings;
    private readonly ILogger<PrinterService> _logger;

    public PrinterService(IOptionsMonitor<HardwareSettings> settings, ILogger<PrinterService> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public HardwareStatusDto GetStatus()
    {
        var s = _settings.CurrentValue;
        return new HardwareStatusDto
        {
            PrinterConfigured = !string.IsNullOrWhiteSpace(s.Printer.PrinterName) || HasDefaultPrinter(),
            PrinterName = string.IsNullOrWhiteSpace(s.Printer.PrinterName) ? "(Windows default printer)" : s.Printer.PrinterName,
            CashDrawerEnabled = s.Printer.AutoOpenCashDrawerOnCash,
            Message = "Printer uses Windows RAW printing (ESC/POS). Cash drawer is triggered via printer kick pulse."
        };
    }

    public Task OpenCashDrawerAsync(CancellationToken cancellationToken = default)
    {
        var s = _settings.CurrentValue;
        var bytes = EscPos.CashDrawerKick(s.Printer.DrawerPin);
        var printerName = s.Printer.PrinterName;
        var pin = s.Printer.DrawerPin;

        // Offload blocking RAW printer I/O so request threads are not tied up.
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            SendToPrinter(printerName, bytes, "CashDrawer");
            _logger.LogInformation("Cash drawer kick sent (pin {Pin}).", pin);
        }, cancellationToken);
    }

    public Task PrintReceiptAsync(Bill bill, bool openCashDrawer, CancellationToken cancellationToken = default)
    {
        var s = _settings.CurrentValue;
        var receipt = BuildReceipt(bill, s);
        var bytes = EscPos.BuildReceipt(receipt, s.Printer.PaperWidthChars, openCashDrawer && s.Printer.AutoOpenCashDrawerOnCash, s.Printer.DrawerPin);
        var printerName = s.Printer.PrinterName;

        // Offload blocking RAW printer I/O so request threads are not tied up.
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            SendToPrinter(printerName, bytes, $"Receipt-{bill.Id}");
            _logger.LogInformation("Receipt printed for bill {BillId} (drawer={Drawer}).", bill.Id, openCashDrawer);
        }, cancellationToken);
    }

    private static ReceiptData BuildReceipt(Bill bill, HardwareSettings s)
    {
        return new ReceiptData
        {
            StoreName = s.Receipt.StoreName,
            StoreAddress = s.Receipt.StoreAddress,
            Phone = s.Receipt.Phone,
            Footer = s.Receipt.Footer,
            Currency = s.Receipt.Currency,
            BillId = bill.Id,
            CreatedAt = bill.CreatedAt.ToLocalTime(),
            PaymentMethod = bill.PaymentMethod,
            Subtotal = bill.Subtotal,
            Tax = bill.Tax,
            Discount = bill.Discount,
            Total = bill.Total,
            Lines = bill.Lines.Select(l => new ReceiptLine(l.Name, l.Quantity, l.UnitPrice, l.LineTotal)).ToList()
        };
    }

    private static bool HasDefaultPrinter()
    {
        try { return !string.IsNullOrWhiteSpace(RawPrinterHelper.GetDefaultPrinter()); }
        catch { return false; }
    }

    private static void SendToPrinter(string configuredPrinterName, byte[] bytes, string docName)
    {
        var printerName = string.IsNullOrWhiteSpace(configuredPrinterName)
            ? RawPrinterHelper.GetDefaultPrinter()
            : configuredPrinterName;

        if (string.IsNullOrWhiteSpace(printerName))
            throw new InvalidOperationException("No printer configured and no Windows default printer found.");

        RawPrinterHelper.SendBytesToPrinter(printerName, bytes, docName);
    }
}

internal record ReceiptLine(string Name, int Qty, decimal UnitPrice, decimal LineTotal);
internal class ReceiptData
{
    public string StoreName { get; set; } = "";
    public string StoreAddress { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Footer { get; set; } = "";
    public string Currency { get; set; } = "AED";
    public string BillId { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string PaymentMethod { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal Tax { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public List<ReceiptLine> Lines { get; set; } = new();
}

internal static class EscPos
{
    private static readonly byte[] Init = [0x1B, 0x40];
    private static readonly byte[] Center = [0x1B, 0x61, 0x01];
    private static readonly byte[] Left = [0x1B, 0x61, 0x00];
    private static readonly byte[] BoldOn = [0x1B, 0x45, 0x01];
    private static readonly byte[] BoldOff = [0x1B, 0x45, 0x00];
    private static readonly byte[] Cut = [0x1D, 0x56, 0x41, 0x10];
    private static readonly byte[] NewLine = [0x0A];

    public static byte[] CashDrawerKick(int pin)
    {
        // ESC p m t1 t2  (m=0 pin2, m=1 pin5)
        byte m = (byte)(pin == 1 ? 1 : 0);
        return [.. Init, 0x1B, 0x70, m, 0x19, 0xFA];
    }

    public static byte[] BuildReceipt(ReceiptData r, int width, bool openDrawer, int drawerPin)
    {
        width = Math.Clamp(width, 24, 48);
        var sb = new List<byte>();
        sb.AddRange(Init);
        if (openDrawer) sb.AddRange(CashDrawerKick(drawerPin));

        sb.AddRange(Center);
        sb.AddRange(BoldOn);
        sb.AddRange(Text(r.StoreName.ToUpperInvariant()));
        sb.AddRange(NewLine);
        sb.AddRange(BoldOff);
        if (!string.IsNullOrWhiteSpace(r.StoreAddress)) { sb.AddRange(Text(r.StoreAddress)); sb.AddRange(NewLine); }
        if (!string.IsNullOrWhiteSpace(r.Phone)) { sb.AddRange(Text("Tel: " + r.Phone)); sb.AddRange(NewLine); }

        sb.AddRange(Left);
        sb.AddRange(Text(Line('-', width))); sb.AddRange(NewLine);
        sb.AddRange(Text($"Bill: {r.BillId}")); sb.AddRange(NewLine);
        sb.AddRange(Text($"Date: {r.CreatedAt:yyyy-MM-dd HH:mm}")); sb.AddRange(NewLine);
        sb.AddRange(Text($"Pay : {r.PaymentMethod}")); sb.AddRange(NewLine);
        sb.AddRange(Text(Line('-', width))); sb.AddRange(NewLine);

        foreach (var line in r.Lines)
        {
            var name = Truncate(line.Name, width);
            sb.AddRange(Text(name)); sb.AddRange(NewLine);
            var left = $" {line.Qty} x {r.Currency} {line.UnitPrice:F2}";
            var right = $"{r.Currency} {line.LineTotal:F2}";
            sb.AddRange(Text(PadSides(left, right, width))); sb.AddRange(NewLine);
        }

        sb.AddRange(Text(Line('-', width))); sb.AddRange(NewLine);
        sb.AddRange(Text(PadSides("Subtotal", $"{r.Currency} {r.Subtotal:F2}", width))); sb.AddRange(NewLine);
        sb.AddRange(Text(PadSides("VAT (5%)", $"{r.Currency} {r.Tax:F2}", width))); sb.AddRange(NewLine);
        if (r.Discount > 0)
        {
            sb.AddRange(Text(PadSides("Discount", $"-{r.Currency} {r.Discount:F2}", width))); sb.AddRange(NewLine);
        }
        sb.AddRange(BoldOn);
        sb.AddRange(Text(PadSides("TOTAL", $"{r.Currency} {r.Total:F2}", width))); sb.AddRange(NewLine);
        sb.AddRange(BoldOff);
        sb.AddRange(Text(Line('-', width))); sb.AddRange(NewLine);

        sb.AddRange(Center);
        if (!string.IsNullOrWhiteSpace(r.Footer)) { sb.AddRange(Text(r.Footer)); sb.AddRange(NewLine); }
        sb.AddRange(Text("Prices in AED")); sb.AddRange(NewLine);
        sb.AddRange(NewLine);
        sb.AddRange(NewLine);
        sb.AddRange(NewLine);
        sb.AddRange(Cut);
        return sb.ToArray();
    }

    private static byte[] Text(string s) => Encoding.ASCII.GetBytes(s.Replace('\r', ' ').Replace('\n', ' '));
    private static string Line(char c, int width) => new(c, width);
    private static string Truncate(string s, int width) => s.Length <= width ? s : s[..(width - 1)] + "…";
    private static string PadSides(string left, string right, int width)
    {
        var space = width - left.Length - right.Length;
        if (space < 1) return Truncate(left + " " + right, width);
        return left + new string(' ', space) + right;
    }
}

internal static class RawPrinterHelper
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public class DOCINFOA
    {
        [MarshalAs(UnmanagedType.LPStr)] public string? pDocName;
        [MarshalAs(UnmanagedType.LPStr)] public string? pOutputFile;
        [MarshalAs(UnmanagedType.LPStr)] public string? pDataType;
    }

    [DllImport("winspool.Drv", EntryPoint = "OpenPrinterA", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern bool OpenPrinter(string szPrinter, out IntPtr hPrinter, IntPtr pd);

    [DllImport("winspool.Drv", EntryPoint = "ClosePrinter", SetLastError = true)]
    public static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.Drv", EntryPoint = "StartDocPrinterA", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern bool StartDocPrinter(IntPtr hPrinter, int level, [In] DOCINFOA di);

    [DllImport("winspool.Drv", EntryPoint = "EndDocPrinter", SetLastError = true)]
    public static extern bool EndDocPrinter(IntPtr hPrinter);

    [DllImport("winspool.Drv", EntryPoint = "StartPagePrinter", SetLastError = true)]
    public static extern bool StartPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.Drv", EntryPoint = "EndPagePrinter", SetLastError = true)]
    public static extern bool EndPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.Drv", EntryPoint = "WritePrinter", SetLastError = true)]
    public static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBytes, int dwCount, out int dwWritten);

    [DllImport("winspool.drv", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern bool GetDefaultPrinter(StringBuilder pszBuffer, ref int pcchBuffer);

    public static string GetDefaultPrinter()
    {
        int size = 0;
        GetDefaultPrinter(new StringBuilder(0), ref size);
        if (size == 0) return string.Empty;
        var sb = new StringBuilder(size);
        return GetDefaultPrinter(sb, ref size) ? sb.ToString().TrimEnd('\0') : string.Empty;
    }

    public static void SendBytesToPrinter(string printerName, byte[] bytes, string docName)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("Direct RAW printing is supported on Windows only. Configure a Windows printer for receipt/cash drawer.");

        if (!OpenPrinter(printerName.Normalize(), out var hPrinter, IntPtr.Zero))
            throw new InvalidOperationException($"Could not open printer '{printerName}'. Error: {Marshal.GetLastWin32Error()}");

        try
        {
            var di = new DOCINFOA { pDocName = docName, pDataType = "RAW" };
            if (!StartDocPrinter(hPrinter, 1, di))
                throw new InvalidOperationException($"StartDocPrinter failed. Error: {Marshal.GetLastWin32Error()}");

            try
            {
                if (!StartPagePrinter(hPrinter)) throw new InvalidOperationException($"StartPagePrinter failed. Error: {Marshal.GetLastWin32Error()}");
                try
                {
                    var unmanaged = Marshal.AllocHGlobal(bytes.Length);
                    try
                    {
                        Marshal.Copy(bytes, 0, unmanaged, bytes.Length);
                        if (!WritePrinter(hPrinter, unmanaged, bytes.Length, out var written) || written != bytes.Length)
                            throw new InvalidOperationException($"WritePrinter failed. Error: {Marshal.GetLastWin32Error()}");
                    }
                    finally { Marshal.FreeHGlobal(unmanaged); }
                }
                finally { EndPagePrinter(hPrinter); }
            }
            finally { EndDocPrinter(hPrinter); }
        }
        finally { ClosePrinter(hPrinter); }
    }
}
