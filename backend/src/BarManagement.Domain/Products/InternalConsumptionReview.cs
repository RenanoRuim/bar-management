namespace BarManagement.Domain.Products;

public sealed class InternalConsumptionReview
{
    private InternalConsumptionReview()
    {
    }

    private InternalConsumptionReview(Guid movementId)
    {
        if (movementId == Guid.Empty)
        {
            throw new ArgumentException("O movimento de consumo interno é obrigatório.", nameof(movementId));
        }

        Id = Guid.NewGuid();
        MovementId = movementId;
        Status = InternalConsumptionReviewStatus.Pendente;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public Guid Id { get; private set; }

    public Guid MovementId { get; private set; }

    public StockMovement Movement { get; private set; } = null!;

    public InternalConsumptionReviewStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? ReviewedAtUtc { get; private set; }

    public Guid? ReviewedByUserId { get; private set; }

    public string? ReviewReason { get; private set; }

    public static InternalConsumptionReview Create(Guid movementId)
    {
        return new InternalConsumptionReview(movementId);
    }

    public void Review(Guid reviewerUserId, bool approved, string reason)
    {
        if (Status != InternalConsumptionReviewStatus.Pendente)
        {
            throw new InvalidOperationException("Este consumo interno já foi revisado.");
        }

        if (reviewerUserId == Guid.Empty)
        {
            throw new ArgumentException("O Admin revisor é obrigatório.", nameof(reviewerUserId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Status = approved
            ? InternalConsumptionReviewStatus.Aprovado
            : InternalConsumptionReviewStatus.Rejeitado;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewedByUserId = reviewerUserId;
        ReviewReason = reason.Trim();
    }
}
