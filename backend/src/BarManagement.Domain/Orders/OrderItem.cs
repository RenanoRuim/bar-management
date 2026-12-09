namespace BarManagement.Domain.Orders;

public sealed class OrderItem
{
    private OrderItem()
    {
        Name = string.Empty;
    }

    private OrderItem(
        Guid orderId,
        Guid? productId,
        Guid? menuDishId,
        Guid? stockMovementId,
        Guid operationId,
        string name,
        int quantity,
        decimal unitPrice,
        Guid createdByUserId)
    {
        if (orderId == Guid.Empty ||
            operationId == Guid.Empty ||
            createdByUserId == Guid.Empty ||
            (productId is null) == (menuDishId is null))
        {
            throw new ArgumentException("Pedido, origem do item, operação e usuário são obrigatórios.");
        }

        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "A quantidade deve ser positiva.");
        }

        if (unitPrice <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "O preço aplicado deve ser positivo.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Id = Guid.NewGuid();
        OrderId = orderId;
        ProductId = productId;
        MenuDishId = menuDishId;
        StockMovementId = stockMovementId;
        OperationId = operationId;
        Name = name.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
        CreatedAtUtc = DateTime.UtcNow;
        CreatedByUserId = createdByUserId;
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid? ProductId { get; private set; }

    public Guid? MenuDishId { get; private set; }

    public Guid? StockMovementId { get; private set; }

    public Guid OperationId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public int Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public ICollection<OrderItemAdjustment> Adjustments { get; private set; } =
        new List<OrderItemAdjustment>();

    public static OrderItem ForBarProduct(
        Guid orderId,
        Guid productId,
        Guid stockMovementId,
        Guid operationId,
        string name,
        int quantity,
        decimal unitPrice,
        Guid createdByUserId)
    {
        return new OrderItem(
            orderId,
            productId,
            menuDishId: null,
            stockMovementId,
            operationId,
            name,
            quantity,
            unitPrice,
            createdByUserId);
    }

    public static OrderItem ForMenuDish(
        Guid orderId,
        Guid menuDishId,
        Guid operationId,
        string name,
        int quantity,
        decimal unitPrice,
        Guid createdByUserId)
    {
        return new OrderItem(
            orderId,
            productId: null,
            menuDishId,
            stockMovementId: null,
            operationId,
            name,
            quantity,
            unitPrice,
            createdByUserId);
    }
}
