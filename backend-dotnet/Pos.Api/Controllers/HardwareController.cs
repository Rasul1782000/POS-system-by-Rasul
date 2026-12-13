using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pos.Api.Data;
using Pos.Api.Models;
using Pos.Api.Services;

namespace Pos.Api.Controllers;

[ApiController]
[Route("api/hardware")]
public class HardwareController : ControllerBase
{
    private readonly IPrinterService _printer;
    private readonly AppDbContext _db;
    private readonly ILogger<HardwareController> _logger;

    public HardwareController(IPrinterService printer, AppDbContext db, ILogger<HardwareController> logger)
    {
        _printer = printer;
        _db = db;
        _logger = logger;
    }

    [HttpGet("status")]
    public ActionResult<HardwareStatusDto> GetStatus() => Ok(_printer.GetStatus());

    [HttpPost("drawer/open")]
    public async Task<IActionResult> OpenDrawer()
    {
        try
        {
            await _printer.OpenCashDrawerAsync();
            return Ok(new { ok = true, message = "Cash drawer command sent." });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to open cash drawer");
            return StatusCode(500, new { ok = false, message = ex.Message });
        }
    }

    [HttpPost("receipt/print")]
    public async Task<IActionResult> PrintReceipt([FromBody] PrintReceiptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.BillId))
            return BadRequest(new { ok = false, message = "billId is required." });

        var bill = await _db.Bills.Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == request.BillId);
        if (bill == null) return NotFound(new { ok = false, message = "Bill not found." });

        try
        {
            await _printer.PrintReceiptAsync(bill, request.OpenCashDrawer);
            return Ok(new { ok = true, message = "Receipt printed." });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to print receipt for bill {BillId}", request.BillId);
            return StatusCode(500, new { ok = false, message = ex.Message });
        }
    }
}
