namespace BarManagement.Domain.Orders;

public sealed class OrderItemAdjustment
{
    private OrderItemAdjustment()
    {
        Reason = string.Empty;
    }

    private OrderItemAdjustment(
        Guid orderItemId,
        Guid operationId,
        int quantityDelta,
        string reason,
        Guid createdByUserId)
    {
        if (orderItemId == Guid.Empty || operationId == Guid.Empty || createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("Item, operação e usuário são obrigatórios.");
        }

        if (quantityDelta >= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(quantityDelta),
                "Uma alteração normal só pode reduzir a quantidade do item.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Id = Guid.NewGuid();
        OrderItemId = orderItemId;
        OperationId = operationId;
        QuantityDelta = quantityDelta;
        Reason = reason.Trim();
        CreatedAtUtc = DateTime.UtcNow;
        CreatedByUserId = createdByUserId;
    }

    public Guid Id { get; private set; }

    public Guid OrderItemId { get; private set; }

    public Guid OperationId { get; private set; }

    public int QuantityDelta { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public static OrderItemAdjustment Create(
        Guid orderItemId,
        Guid operationId,
        int quantityDelta,
        string reason,
        Guid createdByUserId)
    {
        return new OrderItemAdjustment(
            orderItemId,
            operationId,
            quantityDelta,
            reason,
            createdByUserId);
    }
}
