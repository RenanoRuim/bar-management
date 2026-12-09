namespace BarManagement.Domain.Orders;

public sealed class Sale
{
    private Sale()
    {
        ReviewReason = null;
    }

    private Sale(Guid orderId, decimal total, Guid closedByUserId)
    {
        if (orderId == Guid.Empty || closedByUserId == Guid.Empty)
        {
            throw new ArgumentException("Pedido e usuário autenticado são obrigatórios.");
        }

        if (total <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(total), "O total deve ser maior que zero.");
        }

        Id = Guid.NewGuid();
        OrderId = orderId;
        Total = total;
        Status = SaleStatus.Pendente;
        CreatedAtUtc = DateTime.UtcNow;
        ClosedByUserId = closedByUserId;
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public decimal Total { get; private set; }

    public SaleStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public Guid ClosedByUserId { get; private set; }

    public DateTime? ReviewedAtUtc { get; private set; }

    public Guid? ReviewedByUserId { get; private set; }

    public string? ReviewReason { get; private set; }

    public DiningOrder Order { get; private set; } = null!;

    public static Sale Create(Guid orderId, decimal total, Guid closedByUserId)
    {
        return new Sale(orderId, total, closedByUserId);
    }

    public void Review(Guid reviewerUserId, bool validated, string reason)
    {
        if (Status != SaleStatus.Pendente)
        {
            throw new InvalidOperationException("Somente vendas pendentes podem ser revisadas.");
        }

        if (reviewerUserId == Guid.Empty)
        {
            throw new ArgumentException("O Admin revisor é obrigatório.", nameof(reviewerUserId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Status = validated ? SaleStatus.Validada : SaleStatus.Devolvida;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewedByUserId = reviewerUserId;
        ReviewReason = reason.Trim();
    }
}
