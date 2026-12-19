using RestoranNarudzbe.Dtos;
using RestoranNarudzbe.Models;

namespace RestoranNarudzbe.Services;

public interface IOrderNotifier
{
    Task OrderCreatedAsync(OrderResponse order);

    Task OrderStatusChangedAsync(int orderId, OrderStatus status);
}
