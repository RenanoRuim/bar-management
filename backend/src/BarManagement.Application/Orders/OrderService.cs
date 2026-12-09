using BarManagement.Domain.Orders;

namespace BarManagement.Application.Orders;

public sealed class OrderService : IOrderService
{
    private readonly IOrderRepository _repository;

    public OrderService(IOrderRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<RestaurantTable>> GetTablesAsync(CancellationToken cancellationToken)
    {
        return _repository.GetTablesAsync(cancellationToken);
    }

    public Task<RestaurantTable?> GetTableAsync(Guid tableId, CancellationToken cancellationToken)
    {
        return _repository.GetTableAsync(tableId, cancellationToken);
    }

    public Task<RestaurantTable> CreateTableAsync(
        string name,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.CreateTableAsync(name, createdByUserId, cancellationToken);
    }

    public Task<OrderOperationStatus> DeactivateTableAsync(
        Guid tableId,
        CancellationToken cancellationToken)
    {
        return _repository.DeactivateTableAsync(tableId, cancellationToken);
    }

    public Task<IReadOnlyList<DiningOrder>> GetActiveOrdersAsync(
        Guid tableId,
        CancellationToken cancellationToken)
    {
        return _repository.GetActiveOrdersAsync(tableId, cancellationToken);
    }

    public Task<DiningOrder?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return _repository.GetOrderAsync(orderId, cancellationToken);
    }

    public Task<OrderWriteResult> CreateOrderAsync(
        Guid tableId,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.CreateOrderAsync(tableId, createdByUserId, cancellationToken);
    }

    public Task<IReadOnlyList<MenuDish>> GetMenuDishesAsync(CancellationToken cancellationToken)
    {
        return _repository.GetMenuDishesAsync(cancellationToken);
    }

    public Task<MenuDish> CreateMenuDishAsync(
        string name,
        decimal salePrice,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.CreateMenuDishAsync(name, salePrice, createdByUserId, cancellationToken);
    }

    public Task<MenuDish?> UpdateMenuDishAsync(
        Guid dishId,
        string name,
        decimal salePrice,
        Guid updatedByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.UpdateMenuDishAsync(
            dishId,
            name,
            salePrice,
            updatedByUserId,
            cancellationToken);
    }

    public Task<bool> DeactivateMenuDishAsync(Guid dishId, CancellationToken cancellationToken)
    {
        return _repository.DeactivateMenuDishAsync(dishId, cancellationToken);
    }

    public Task<OrderItemWriteResult> AddItemAsync(
        Guid orderId,
        Guid operationId,
        Guid? productId,
        Guid? menuDishId,
        int quantity,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.AddItemAsync(
            orderId,
            operationId,
            productId,
            menuDishId,
            quantity,
            createdByUserId,
            cancellationToken);
    }

    public Task<OrderItemWriteResult> ReduceItemAsync(
        Guid orderId,
        Guid itemId,
        Guid operationId,
        int quantity,
        string reason,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.ReduceItemAsync(
            orderId,
            itemId,
            operationId,
            quantity,
            reason,
            createdByUserId,
            cancellationToken);
    }

    public Task<OrderWriteResult> CloseOrderAsync(
        Guid orderId,
        Guid closedByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.CloseOrderAsync(orderId, closedByUserId, cancellationToken);
    }

    public Task<IReadOnlyList<Sale>> GetPendingSalesAsync(CancellationToken cancellationToken)
    {
        return _repository.GetPendingSalesAsync(cancellationToken);
    }

    public Task<Sale?> GetSaleAsync(Guid saleId, CancellationToken cancellationToken)
    {
        return _repository.GetSaleAsync(saleId, cancellationToken);
    }

    public Task<OrderWriteResult> ReviewSaleAsync(
        Guid saleId,
        Guid reviewerUserId,
        bool validated,
        string reason,
        CancellationToken cancellationToken)
    {
        return _repository.ReviewSaleAsync(
            saleId,
            reviewerUserId,
            validated,
            reason,
            cancellationToken);
    }
}
