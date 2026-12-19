using BarManagement.Application.Orders;
using BarManagement.Domain.Finance;
using BarManagement.Domain.Orders;
using BarManagement.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BarManagement.Infrastructure.Persistence;

public sealed class OrderRepository : IOrderRepository
{
    private readonly BarManagementDbContext _dbContext;

    public OrderRepository(BarManagementDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<RestaurantTable>> GetTablesAsync(
        CancellationToken cancellationToken)
    {
        return await _dbContext.RestaurantTables
            .AsNoTracking()
            .Where(table => table.IsActive)
            .OrderBy(table => table.Name)
            .ToListAsync(cancellationToken);
    }

    public Task<RestaurantTable?> GetTableAsync(
        Guid tableId,
        CancellationToken cancellationToken)
    {
        return _dbContext.RestaurantTables
            .AsNoTracking()
            .FirstOrDefaultAsync(
                table => table.Id == tableId && table.IsActive,
                cancellationToken);
    }

    public async Task<RestaurantTable> CreateTableAsync(
        string name,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        var table = RestaurantTable.Create(name, createdByUserId);
        await _dbContext.RestaurantTables.AddAsync(table, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return table;
    }

    public async Task<OrderOperationStatus> DeactivateTableAsync(
        Guid tableId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        var locked = await _dbContext.RestaurantTables
            .Where(table => table.Id == tableId && table.IsActive)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(table => table.IsActive, table => table.IsActive),
                cancellationToken);
        if (locked == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return OrderOperationStatus.NotFound;
        }

        var hasOpenOrders = await _dbContext.DiningOrders.AnyAsync(
            order => order.TableId == tableId && order.Status == DiningOrderStatus.Aberto,
            cancellationToken);
        if (hasOpenOrders)
        {
            await transaction.RollbackAsync(cancellationToken);
            return OrderOperationStatus.TableHasOpenOrder;
        }

        var table = await _dbContext.RestaurantTables
            .FirstAsync(item => item.Id == tableId, cancellationToken);
        table.Deactivate();
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return OrderOperationStatus.Success;
    }

    public async Task<IReadOnlyList<DiningOrder>> GetActiveOrdersAsync(
        Guid tableId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.DiningOrders
            .AsNoTracking()
            .Include(order => order.Table)
            .Include(order => order.Items)
                .ThenInclude(item => item.Adjustments)
            .Where(order =>
                order.TableId == tableId &&
                order.Status == DiningOrderStatus.Aberto)
            .OrderBy(order => order.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public Task<DiningOrder?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return _dbContext.DiningOrders
            .AsNoTracking()
            .Include(order => order.Table)
            .Include(order => order.Items)
                .ThenInclude(item => item.Adjustments)
            .FirstOrDefaultAsync(order => order.Id == orderId, cancellationToken);
    }

    public async Task<OrderWriteResult> CreateOrderAsync(
        Guid tableId,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        var tableLocked = await _dbContext.RestaurantTables
            .Where(table => table.Id == tableId && table.IsActive)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(table => table.IsActive, table => table.IsActive),
                cancellationToken);
        if (tableLocked == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new OrderWriteResult(OrderOperationStatus.NotFound);
        }

        var order = DiningOrder.Create(tableId, createdByUserId);
        await _dbContext.DiningOrders.AddAsync(order, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new OrderWriteResult(OrderOperationStatus.Success, order);
    }

    public async Task<IReadOnlyList<MenuDish>> GetMenuDishesAsync(
        CancellationToken cancellationToken)
    {
        return await _dbContext.MenuDishes
            .AsNoTracking()
            .Where(dish => dish.IsActive)
            .OrderBy(dish => dish.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<MenuDish> CreateMenuDishAsync(
        string name,
        decimal salePrice,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        var dish = MenuDish.Create(name, salePrice, createdByUserId);
        await _dbContext.MenuDishes.AddAsync(dish, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return dish;
    }

    public async Task<MenuDish?> UpdateMenuDishAsync(
        Guid dishId,
        string name,
        decimal salePrice,
        Guid updatedByUserId,
        CancellationToken cancellationToken)
    {
        var dish = await _dbContext.MenuDishes.FirstOrDefaultAsync(
            item => item.Id == dishId && item.IsActive,
            cancellationToken);
        if (dish is null)
        {
            return null;
        }

        dish.Update(name, salePrice, updatedByUserId);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return dish;
    }

    public async Task<bool> DeactivateMenuDishAsync(
        Guid dishId,
        CancellationToken cancellationToken)
    {
        var dish = await _dbContext.MenuDishes.FirstOrDefaultAsync(
            item => item.Id == dishId && item.IsActive,
            cancellationToken);
        if (dish is null)
        {
            return false;
        }

        dish.Deactivate();
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<OrderItemWriteResult> AddItemAsync(
        Guid orderId,
        Guid operationId,
        Guid? productId,
        Guid? menuDishId,
        int quantity,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0 ||
            operationId == Guid.Empty ||
            (productId is null) == (menuDishId is null))
        {
            return new OrderItemWriteResult(OrderOperationStatus.Conflict);
        }

        var previousItem = await FindItemByOperationIdAsync(operationId, cancellationToken);
        if (previousItem is not null)
        {
            return Matches(previousItem, orderId, productId, menuDishId, quantity)
                ? new OrderItemWriteResult(OrderOperationStatus.AlreadyApplied, previousItem)
                : new OrderItemWriteResult(OrderOperationStatus.Conflict);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        OrderItem? item = null;
        StockMovement? movement = null;
        try
        {
            var orderStatus = await LockOpenOrderAsync(orderId, cancellationToken);
            if (orderStatus != OrderOperationStatus.Success)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new OrderItemWriteResult(orderStatus);
            }

            previousItem = await FindItemByOperationIdAsync(operationId, cancellationToken);
            if (previousItem is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Matches(previousItem, orderId, productId, menuDishId, quantity)
                    ? new OrderItemWriteResult(OrderOperationStatus.AlreadyApplied, previousItem)
                    : new OrderItemWriteResult(OrderOperationStatus.Conflict);
            }

            if (productId is not null)
            {
                var product = await _dbContext.Products.FirstOrDefaultAsync(
                    candidate => candidate.Id == productId &&
                                 candidate.IsActive &&
                                 candidate.Sector == StockSector.Bar,
                    cancellationToken);
                if (product is null || product.SalePrice is null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new OrderItemWriteResult(OrderOperationStatus.NotFound);
                }

                var balance = await StockBalanceUpdater.ApplyAsync(
                    _dbContext,
                    product.Id,
                    StockSector.Bar,
                    StockMovementType.Retirada,
                    quantity,
                    cancellationToken);
                if (!balance.Updated)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return balance.Quantity is null
                        ? new OrderItemWriteResult(OrderOperationStatus.NotFound)
                        : new OrderItemWriteResult(
                            OrderOperationStatus.InsufficientStock,
                            CurrentStock: balance.Quantity);
                }

                movement = StockMovement.Create(
                    product.Id,
                    operationId,
                    StockMovementType.Retirada,
                    quantity,
                    balance.Quantity!.Value,
                    createdByUserId,
                    StockExitReason.Venda);
                item = OrderItem.ForBarProduct(
                    orderId,
                    product.Id,
                    movement.Id,
                    operationId,
                    product.Name,
                    quantity,
                    product.SalePrice.Value,
                    createdByUserId);
                await _dbContext.StockMovements.AddAsync(movement, cancellationToken);
            }
            else
            {
                var dish = await _dbContext.MenuDishes.FirstOrDefaultAsync(
                    candidate => candidate.Id == menuDishId && candidate.IsActive,
                    cancellationToken);
                if (dish is null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new OrderItemWriteResult(OrderOperationStatus.NotFound);
                }

                var today = GetSaoPauloDate(DateTime.UtcNow);
                var publishedMenu = await _dbContext.DailyMenus
                    .AsNoTracking()
                    .Include(menu => menu.Items)
                    .FirstOrDefaultAsync(
                        menu =>
                            menu.MenuDate == today &&
                            menu.Status == DailyMenuStatus.Publicado,
                        cancellationToken);
                var menuItemName = dish.Name;
                var menuItemPrice = dish.SalePrice;
                if (publishedMenu is not null)
                {
                    var menuItem = publishedMenu.Items
                        .FirstOrDefault(candidate => candidate.DishId == dish.Id);
                    if (menuItem is null || !menuItem.IsAvailable)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        return new OrderItemWriteResult(
                            OrderOperationStatus.MenuUnavailable);
                    }

                    menuItemName = menuItem!.DishName;
                    menuItemPrice = menuItem.Price;
                }

                item = OrderItem.ForMenuDish(
                    orderId,
                    dish.Id,
                    operationId,
                    menuItemName,
                    quantity,
                    menuItemPrice,
                    createdByUserId);
            }

            await _dbContext.OrderItems.AddAsync(item, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new OrderItemWriteResult(OrderOperationStatus.Success, item);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            Detach(item);
            Detach(movement);
            var existing = await FindItemByOperationIdAsync(operationId, cancellationToken);
            return existing is not null &&
                   Matches(existing, orderId, productId, menuDishId, quantity)
                ? new OrderItemWriteResult(OrderOperationStatus.AlreadyApplied, existing)
                : new OrderItemWriteResult(OrderOperationStatus.Conflict);
        }
    }

    public async Task<OrderItemWriteResult> ReduceItemAsync(
        Guid orderId,
        Guid itemId,
        Guid operationId,
        int quantity,
        string reason,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0 || operationId == Guid.Empty || string.IsNullOrWhiteSpace(reason))
        {
            return new OrderItemWriteResult(OrderOperationStatus.Conflict);
        }

        var previous = await _dbContext.OrderItemAdjustments
            .AsNoTracking()
            .FirstOrDefaultAsync(
                adjustment => adjustment.OperationId == operationId,
                cancellationToken);
        if (previous is not null)
        {
            return previous.OrderItemId == itemId &&
                   previous.QuantityDelta == -quantity &&
                   previous.Reason == reason.Trim()
                ? new OrderItemWriteResult(OrderOperationStatus.AlreadyApplied)
                : new OrderItemWriteResult(OrderOperationStatus.Conflict);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        try
        {
            var orderStatus = await LockOpenOrderAsync(orderId, cancellationToken);
            if (orderStatus != OrderOperationStatus.Success)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new OrderItemWriteResult(orderStatus);
            }

            previous = await _dbContext.OrderItemAdjustments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    adjustment => adjustment.OperationId == operationId,
                    cancellationToken);
            if (previous is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return previous.OrderItemId == itemId &&
                       previous.QuantityDelta == -quantity &&
                       previous.Reason == reason.Trim()
                    ? new OrderItemWriteResult(OrderOperationStatus.AlreadyApplied)
                    : new OrderItemWriteResult(OrderOperationStatus.Conflict);
            }

            var item = await _dbContext.OrderItems
                .Include(orderItem => orderItem.Adjustments)
                .FirstOrDefaultAsync(
                    orderItem => orderItem.Id == itemId && orderItem.OrderId == orderId,
                    cancellationToken);
            if (item is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new OrderItemWriteResult(OrderOperationStatus.NotFound);
            }

            var availableQuantity = item.Quantity + item.Adjustments.Sum(
                adjustment => adjustment.QuantityDelta);
            if (quantity > availableQuantity)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new OrderItemWriteResult(
                    OrderOperationStatus.Conflict,
                    item,
                    availableQuantity);
            }

            await _dbContext.OrderItemAdjustments.AddAsync(
                OrderItemAdjustment.Create(
                    itemId,
                    operationId,
                    -quantity,
                    reason,
                    createdByUserId),
                cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new OrderItemWriteResult(OrderOperationStatus.Success, item);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            var existing = await _dbContext.OrderItemAdjustments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    adjustment => adjustment.OperationId == operationId,
                    cancellationToken);
            return existing is not null &&
                   existing.OrderItemId == itemId &&
                   existing.QuantityDelta == -quantity &&
                   existing.Reason == reason.Trim()
                ? new OrderItemWriteResult(OrderOperationStatus.AlreadyApplied)
                : new OrderItemWriteResult(OrderOperationStatus.Conflict);
        }
    }

    public async Task<OrderWriteResult> CloseOrderAsync(
        Guid orderId,
        Guid closedByUserId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        var orderStatus = await LockOpenOrderAsync(orderId, cancellationToken);
        if (orderStatus != OrderOperationStatus.Success)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new OrderWriteResult(orderStatus);
        }

        var order = await _dbContext.DiningOrders
            .Include(candidate => candidate.Items)
                .ThenInclude(item => item.Adjustments)
            .FirstAsync(candidate => candidate.Id == orderId, cancellationToken);
        var total = order.Items.Sum(item =>
            (decimal)(item.Quantity + item.Adjustments.Sum(adjustment => adjustment.QuantityDelta)) *
            item.UnitPrice);
        if (total <= 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new OrderWriteResult(OrderOperationStatus.EmptyOrder);
        }

        order.Close(closedByUserId);
        var sale = Sale.Create(order.Id, total, closedByUserId);
        await _dbContext.Sales.AddAsync(sale, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new OrderWriteResult(OrderOperationStatus.Success, order, sale);
    }

    public async Task<IReadOnlyList<Sale>> GetPendingSalesAsync(
        CancellationToken cancellationToken)
    {
        return await _dbContext.Sales
            .AsNoTracking()
            .Include(sale => sale.Order)
                .ThenInclude(order => order.Table)
            .Include(sale => sale.Order)
                .ThenInclude(order => order.Items)
                    .ThenInclude(item => item.Adjustments)
            .Where(sale => sale.Status == SaleStatus.Pendente)
            .OrderBy(sale => sale.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public Task<Sale?> GetSaleAsync(Guid saleId, CancellationToken cancellationToken)
    {
        return _dbContext.Sales
            .AsNoTracking()
            .Include(sale => sale.Order)
                .ThenInclude(order => order.Table)
            .Include(sale => sale.Order)
                .ThenInclude(order => order.Items)
                    .ThenInclude(item => item.Adjustments)
            .FirstOrDefaultAsync(sale => sale.Id == saleId, cancellationToken);
    }

    public async Task<OrderWriteResult> ReviewSaleAsync(
        Guid saleId,
        Guid reviewerUserId,
        bool validated,
        string reason,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        var saleLocked = await _dbContext.Sales
            .Where(sale => sale.Id == saleId && sale.Status == SaleStatus.Pendente)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(sale => sale.ReviewReason, sale => sale.ReviewReason),
                cancellationToken);
        if (saleLocked == 0)
        {
            var saleExists = await _dbContext.Sales.AnyAsync(
                sale => sale.Id == saleId,
                cancellationToken);
            await transaction.RollbackAsync(cancellationToken);
            return new OrderWriteResult(
                saleExists ? OrderOperationStatus.Conflict : OrderOperationStatus.NotFound);
        }

        var sale = await _dbContext.Sales
            .Include(candidate => candidate.Order)
            .FirstAsync(candidate => candidate.Id == saleId, cancellationToken);
        sale.Review(reviewerUserId, validated, reason);
        if (!validated)
        {
            var orderLocked = await _dbContext.DiningOrders
                .Where(order =>
                    order.Id == sale.OrderId &&
                    order.Status == DiningOrderStatus.Fechado)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        order => order.LastChangedAtUtc,
                        DateTime.UtcNow),
                    cancellationToken);
            if (orderLocked == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new OrderWriteResult(OrderOperationStatus.Conflict);
            }

            sale.Order.ReopenAfterReturn();
        }
        else
        {
            var receivableExists = await _dbContext.FinancialEntries
                .AnyAsync(
                    entry => entry.SaleId == saleId,
                    cancellationToken);
            if (!receivableExists)
            {
                var revenueCategoryId = await _dbContext.FinancialCategories
                    .AsNoTracking()
                    .Where(category =>
                        category.IsActive &&
                        category.Kind == FinancialCategoryKind.Receita)
                    .OrderByDescending(category =>
                        category.Id == FinancialCategory.DefaultSalesRevenueCategoryId)
                    .ThenBy(category => category.Name)
                    .Select(category => (Guid?)category.Id)
                    .FirstOrDefaultAsync(cancellationToken);
                if (revenueCategoryId is null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new OrderWriteResult(OrderOperationStatus.Conflict);
                }

                var validatedAtUtc = sale.ReviewedAtUtc!.Value;
                var receivable = FinancialEntry.CreateReceivableForSale(
                    revenueCategoryId.Value,
                    sale.Id,
                    $"Venda validada {sale.Id}",
                    sale.Total,
                    validatedAtUtc,
                    reviewerUserId);
                await _dbContext.FinancialEntries.AddAsync(
                    receivable,
                    cancellationToken);
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new OrderWriteResult(OrderOperationStatus.Success, sale.Order, sale);
    }

    private async Task<OrderOperationStatus> LockOpenOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var locked = await _dbContext.DiningOrders
            .Where(order =>
                order.Id == orderId &&
                order.Status == DiningOrderStatus.Aberto)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    order => order.LastChangedAtUtc,
                    DateTime.UtcNow),
                cancellationToken);
        if (locked > 0)
        {
            return OrderOperationStatus.Success;
        }

        var exists = await _dbContext.DiningOrders
            .AnyAsync(order => order.Id == orderId, cancellationToken);
        return exists ? OrderOperationStatus.Closed : OrderOperationStatus.NotFound;
    }

    private Task<OrderItem?> FindItemByOperationIdAsync(
        Guid operationId,
        CancellationToken cancellationToken)
    {
        return _dbContext.OrderItems
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.OperationId == operationId, cancellationToken);
    }

    private static bool Matches(
        OrderItem item,
        Guid orderId,
        Guid? productId,
        Guid? menuDishId,
        int quantity)
    {
        return item.OrderId == orderId &&
               item.ProductId == productId &&
               item.MenuDishId == menuDishId &&
               item.Quantity == quantity;
    }

    private static DateOnly GetSaoPauloDate(DateTime utcNow)
    {
        TimeZoneInfo timezone;
        try
        {
            timezone = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        }
        catch (TimeZoneNotFoundException)
        {
            timezone = TimeZoneInfo.FindSystemTimeZoneById(
                "E. South America Standard Time");
        }

        var local = TimeZoneInfo.ConvertTimeFromUtc(utcNow, timezone);
        return DateOnly.FromDateTime(local);
    }

    private void Detach(object? entity)
    {
        if (entity is not null)
        {
            _dbContext.Entry(entity).State = EntityState.Detached;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
    }
}
