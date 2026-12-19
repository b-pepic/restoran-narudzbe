using RestoranNarudzbe.Dtos;
using RestoranNarudzbe.Models;

namespace RestoranNarudzbe.Hubs;

public interface IOrdersClient
{
    Task OrderCreated(OrderResponse order);

    Task OrderStatusChanged(int orderId, OrderStatus status);
}
