using BarManagement.Domain.Orders;

namespace BarManagement.Application.Orders;

public interface IOrderRepository
{
    Task<IReadOnlyList<RestaurantTable>> GetTablesAsync(CancellationToken cancellationToken);

    Task<RestaurantTable?> GetTableAsync(Guid tableId, CancellationToken cancellationToken);

    Task<RestaurantTable> CreateTableAsync(
        string name,
        Guid createdByUserId,
        CancellationToken cancellationToken);

    Task<OrderOperationStatus> DeactivateTableAsync(
        Guid tableId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DiningOrder>> GetActiveOrdersAsync(
        Guid tableId,
        CancellationToken cancellationToken);

    Task<DiningOrder?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken);

    Task<OrderWriteResult> CreateOrderAsync(
        Guid tableId,
        Guid createdByUserId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MenuDish>> GetMenuDishesAsync(CancellationToken cancellationToken);

    Task<MenuDish> CreateMenuDishAsync(
        string name,
        decimal salePrice,
        Guid createdByUserId,
        CancellationToken cancellationToken);

    Task<MenuDish?> UpdateMenuDishAsync(
        Guid dishId,
        string name,
        decimal salePrice,
        Guid updatedByUserId,
        CancellationToken cancellationToken);

    Task<bool> DeactivateMenuDishAsync(Guid dishId, CancellationToken cancellationToken);

    Task<OrderItemWriteResult> AddItemAsync(
        Guid orderId,
        Guid operationId,
        Guid? productId,
        Guid? menuDishId,
        int quantity,
        Guid createdByUserId,
        CancellationToken cancellationToken);

    Task<OrderItemWriteResult> ReduceItemAsync(
        Guid orderId,
        Guid itemId,
        Guid operationId,
        int quantity,
        string reason,
        Guid createdByUserId,
        CancellationToken cancellationToken);

    Task<OrderWriteResult> CloseOrderAsync(
        Guid orderId,
        Guid closedByUserId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Sale>> GetPendingSalesAsync(CancellationToken cancellationToken);

    Task<Sale?> GetSaleAsync(Guid saleId, CancellationToken cancellationToken);

    Task<OrderWriteResult> ReviewSaleAsync(
        Guid saleId,
        Guid reviewerUserId,
        bool validated,
        string reason,
        CancellationToken cancellationToken);
}
