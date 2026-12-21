using Microsoft.EntityFrameworkCore;
using RestoranNarudzbe.Dtos;
using RestoranNarudzbe.Models;
using RestoranNarudzbe.Services;

namespace RestoranNarudzbe.Tests;

public class OrderServiceTests : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private readonly PostgresFixture _fixture;
    private readonly FakeOrderNotifier _notifier = new();

    public OrderServiceTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync()
    {
        return _fixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }

    [Fact]
    public async Task CreateOrderAsync_ValidRequest_SavesOrderWithPriceSnapshot()
    {
        await AddTableAsync(3);
        var pizza = await AddMenuItemAsync("Margherita", 8.50m);

        await using var db = _fixture.CreateContext();
        var service = new OrderService(db, _notifier);

        var result = await service.CreateOrderAsync(CreateRequest(3, pizza.Id, quantity: 2));

        Assert.True(result.IsSuccess);
        Assert.Equal(17.00m, result.Order!.TotalPrice);

        await ChangeMenuItemPriceAsync(pizza.Id, 9.50m);

        await using var checkDb = _fixture.CreateContext();
        var savedOrder = await checkDb.Orders
            .Include(x => x.Items)
            .SingleAsync(x => x.Id == result.Order.Id);

        Assert.Equal(OrderStatus.New, savedOrder.Status);
        var savedItem = Assert.Single(savedOrder.Items);
        Assert.Equal("Margherita", savedItem.Name);
        Assert.Equal(8.50m, savedItem.UnitPrice);

        var notifiedOrder = Assert.Single(_notifier.CreatedOrders);
        Assert.Equal(result.Order.Id, notifiedOrder.Id);
    }

    [Fact]
    public async Task CreateOrderAsync_TableDoesNotExist_ReturnsInvalidAndSavesNothing()
    {
        var pizza = await AddMenuItemAsync("Margherita", 8.50m);

        await using var db = _fixture.CreateContext();
        var service = new OrderService(db, _notifier);

        var result = await service.CreateOrderAsync(CreateRequest(40, pizza.Id));

        Assert.Equal(OrderError.Invalid, result.Error);

        await using var checkDb = _fixture.CreateContext();
        Assert.False(await checkDb.Orders.AnyAsync());

        Assert.Empty(_notifier.CreatedOrders);
    }

    [Fact]
    public async Task CreateOrderAsync_MenuItemDoesNotExist_ReturnsInvalid()
    {
        await AddTableAsync(3);

        await using var db = _fixture.CreateContext();
        var service = new OrderService(db, _notifier);

        var result = await service.CreateOrderAsync(CreateRequest(3, 99999));

        Assert.Equal(OrderError.Invalid, result.Error);

        Assert.Empty(_notifier.CreatedOrders);
    }

    [Fact]
    public async Task CreateOrderAsync_MenuItemUnavailable_ReturnsInvalid()
    {
        await AddTableAsync(3);
        var fish = await AddMenuItemAsync("Brancin", 24.00m, isAvailable: false);

        await using var db = _fixture.CreateContext();
        var service = new OrderService(db, _notifier);

        var result = await service.CreateOrderAsync(CreateRequest(3, fish.Id));

        Assert.Equal(OrderError.Invalid, result.Error);

        Assert.Empty(_notifier.CreatedOrders);
    }

    [Fact]
    public async Task ChangeStatusAsync_AllowedTransition_SavesNewStatus()
    {
        var orderId = await CreateTestOrderAsync();

        await using var db = _fixture.CreateContext();
        var service = new OrderService(db, _notifier);

        var result = await service.ChangeStatusAsync(orderId, OrderStatus.InProgress);

        Assert.True(result.IsSuccess);

        await using var checkDb = _fixture.CreateContext();
        var savedOrder = await checkDb.Orders.SingleAsync(x => x.Id == orderId);
        Assert.Equal(OrderStatus.InProgress, savedOrder.Status);

        var change = Assert.Single(_notifier.StatusChanges);
        Assert.Equal((orderId, OrderStatus.InProgress), change);
    }

    [Fact]
    public async Task ChangeStatusAsync_ForbiddenTransition_ReturnsInvalidAndKeepsStatus()
    {
        var orderId = await CreateTestOrderAsync();

        await using var db = _fixture.CreateContext();
        var service = new OrderService(db, _notifier);

        var result = await service.ChangeStatusAsync(orderId, OrderStatus.Ready);

        Assert.Equal(OrderError.Invalid, result.Error);

        await using var checkDb = _fixture.CreateContext();
        var savedOrder = await checkDb.Orders.SingleAsync(x => x.Id == orderId);
        Assert.Equal(OrderStatus.New, savedOrder.Status);

        Assert.Empty(_notifier.StatusChanges);
    }

    [Fact]
    public async Task ChangeStatusAsync_OrderDoesNotExist_ReturnsNotFound()
    {
        await using var db = _fixture.CreateContext();
        var service = new OrderService(db, _notifier);

        var result = await service.ChangeStatusAsync(99999, OrderStatus.InProgress);

        Assert.Equal(OrderError.NotFound, result.Error);

        Assert.Empty(_notifier.StatusChanges);
    }

    [Fact]
    public async Task ChangeStatusAsync_ChangedByOtherRequest_ReturnsConflict()
    {
        var orderId = await CreateTestOrderAsync();

        await using var db = _fixture.CreateContext();
        await db.Orders.SingleAsync(x => x.Id == orderId);

        await using var otherDb = _fixture.CreateContext();
        await otherDb.Database.ExecuteSqlAsync($"UPDATE orders SET status = 4 WHERE id = {orderId}");

        var service = new OrderService(db, _notifier);
        var result = await service.ChangeStatusAsync(orderId, OrderStatus.InProgress);

        Assert.Equal(OrderError.Conflict, result.Error);

        await using var checkDb = _fixture.CreateContext();
        var savedOrder = await checkDb.Orders.SingleAsync(x => x.Id == orderId);
        Assert.Equal(OrderStatus.Cancelled, savedOrder.Status);

        Assert.Empty(_notifier.StatusChanges);
    }

    private async Task AddTableAsync(int number)
    {
        await using var db = _fixture.CreateContext();
        db.Tables.Add(new Table { Number = number, Seats = 4 });
        await db.SaveChangesAsync();
    }

    private async Task<MenuItem> AddMenuItemAsync(string name, decimal price, bool isAvailable = true)
    {
        await using var db = _fixture.CreateContext();
        var menuItem = new MenuItem
        {
            Name = name,
            Price = price,
            Category = "Test",
            IsAvailable = isAvailable
        };
        db.MenuItems.Add(menuItem);
        await db.SaveChangesAsync();
        return menuItem;
    }

    private async Task ChangeMenuItemPriceAsync(int menuItemId, decimal newPrice)
    {
        await using var db = _fixture.CreateContext();
        var menuItem = await db.MenuItems.SingleAsync(x => x.Id == menuItemId);
        menuItem.Price = newPrice;
        await db.SaveChangesAsync();
    }

    private async Task<int> CreateTestOrderAsync()
    {
        await AddTableAsync(3);
        var pizza = await AddMenuItemAsync("Margherita", 8.50m);

        await using var db = _fixture.CreateContext();
        var service = new OrderService(db, new FakeOrderNotifier());
        var result = await service.CreateOrderAsync(CreateRequest(3, pizza.Id));
        return result.Order!.Id;
    }

    private static CreateOrderRequest CreateRequest(int tableNumber, int menuItemId, int quantity = 1)
    {
        return new CreateOrderRequest
        {
            TableNumber = tableNumber,
            Items =
            {
                new CreateOrderItemRequest { MenuItemId = menuItemId, Quantity = quantity }
            }
        };
    }
}