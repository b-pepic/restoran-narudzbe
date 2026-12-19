using Microsoft.AspNetCore.SignalR;
using RestoranNarudzbe.Dtos;
using RestoranNarudzbe.Models;
using RestoranNarudzbe.Services;

namespace RestoranNarudzbe.Hubs;

public class SignalROrderNotifier : IOrderNotifier
{
    private readonly IHubContext<OrdersHub, IOrdersClient> _hubContext;

    public SignalROrderNotifier(IHubContext<OrdersHub, IOrdersClient> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task OrderCreatedAsync(OrderResponse order)
    {
        return _hubContext.Clients.All.OrderCreated(order);
    }

    public Task OrderStatusChangedAsync(int orderId, OrderStatus status)
    {
        return _hubContext.Clients.All.OrderStatusChanged(orderId, status);
    }
}
