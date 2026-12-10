using Microsoft.AspNetCore.SignalR;

namespace Pos.Api;

public class PosHub : Hub
{
    public async Task SendStockUpdate(string productId, int newQuantity)
    {
        await Clients.All.SendAsync("ReceiveStockUpdate", productId, newQuantity);
    }
}
