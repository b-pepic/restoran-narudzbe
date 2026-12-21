using RestoranNarudzbe.Dtos;
using RestoranNarudzbe.Models;
using RestoranNarudzbe.Services;

namespace RestoranNarudzbe.Tests;

public class FakeOrderNotifier : IOrderNotifier
{
    public List<OrderResponse> CreatedOrders { get; } = new();
    public List<(int OrderId, OrderStatus Status)> StatusChanges { get; } = new();

    public Task OrderCreatedAsync(OrderResponse order)
    {
        CreatedOrders.Add(order);

        return Task.CompletedTask;
    }

    public Task OrderStatusChangedAsync(int orderId, OrderStatus status)
    {
        StatusChanges.Add((orderId, status));

        return Task.CompletedTask;
    }
}
