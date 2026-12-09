namespace BarManagement.Domain.Orders;

public sealed class DiningOrder
{
    private DiningOrder()
    {
    }

    private DiningOrder(Guid tableId, Guid createdByUserId)
    {
        if (tableId == Guid.Empty || createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("Mesa e usuário autenticado são obrigatórios.");
        }

        Id = Guid.NewGuid();
        TableId = tableId;
        Status = DiningOrderStatus.Aberto;
        CreatedAtUtc = DateTime.UtcNow;
        LastChangedAtUtc = CreatedAtUtc;
        CreatedByUserId = createdByUserId;
    }

    public Guid Id { get; private set; }

    public Guid TableId { get; private set; }

    public DiningOrderStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime LastChangedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTime? ClosedAtUtc { get; private set; }

    public Guid? ClosedByUserId { get; private set; }

    public ICollection<OrderItem> Items { get; private set; } = new List<OrderItem>();

    public RestaurantTable Table { get; private set; } = null!;

    public ICollection<Sale> Sales { get; private set; } = new List<Sale>();

    public static DiningOrder Create(Guid tableId, Guid createdByUserId)
    {
        return new DiningOrder(tableId, createdByUserId);
    }

    public void Close(Guid closedByUserId)
    {
        if (Status != DiningOrderStatus.Aberto)
        {
            throw new InvalidOperationException("Somente pedidos abertos podem ser fechados.");
        }

        if (closedByUserId == Guid.Empty)
        {
            throw new ArgumentException("O usuário autenticado é obrigatório.", nameof(closedByUserId));
        }

        Status = DiningOrderStatus.Fechado;
        ClosedAtUtc = DateTime.UtcNow;
        ClosedByUserId = closedByUserId;
    }

    public void ReopenAfterReturn()
    {
        if (Status != DiningOrderStatus.Fechado)
        {
            throw new InvalidOperationException("Somente pedidos fechados podem ser reabertos.");
        }

        Status = DiningOrderStatus.Aberto;
        ClosedAtUtc = null;
        ClosedByUserId = null;
    }
}
