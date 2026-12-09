namespace BarManagement.Domain.Products;

public sealed class StockMovement
{
    private StockMovement()
    {
    }

    private StockMovement(
        Guid productId,
        Guid operationId,
        StockMovementType type,
        int quantity,
        int quantityAfter,
        Guid? createdByUserId,
        StockExitReason? exitReason,
        Guid? compensatesMovementId,
        string? justification)
    {
        if (productId == Guid.Empty)
        {
            throw new ArgumentException("O produto é obrigatório.", nameof(productId));
        }

        if (operationId == Guid.Empty)
        {
            throw new ArgumentException("O identificador da operação é obrigatório.", nameof(operationId));
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), "O tipo de movimentação não é válido.");
        }

        if (type == StockMovementType.SaldoInicial)
        {
            if (quantity < 0 || quantityAfter != quantity)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(quantity),
                    "O saldo inicial precisa ser igual à quantidade cadastrada.");
            }
        }
        else if (quantityAfter < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(quantity),
                "O saldo final da movimentação não pode ser negativo.");
        }

        if (type == StockMovementType.Entrada && quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "A entrada precisa ser positiva.");
        }

        if (type == StockMovementType.Retirada &&
            (quantity <= 0 ||
             exitReason is null ||
             !Enum.IsDefined(exitReason.Value) ||
             compensatesMovementId is not null))
        {
            throw new ArgumentException(
                "Uma retirada exige quantidade positiva e motivo válido.",
                nameof(exitReason));
        }

        if (type == StockMovementType.AjusteCompensatorio &&
            (quantity == 0 ||
             compensatesMovementId is null ||
             compensatesMovementId == Guid.Empty ||
             string.IsNullOrWhiteSpace(justification)))
        {
            throw new ArgumentException(
                "Um ajuste compensatório exige delta, movimento de origem e justificativa.",
                nameof(compensatesMovementId));
        }

        if ((type is StockMovementType.SaldoInicial or StockMovementType.Entrada) &&
            (exitReason is not null || compensatesMovementId is not null || justification is not null))
        {
            throw new ArgumentException(
                "Entradas e saldos iniciais não aceitam motivo de saída ou compensação.",
                nameof(exitReason));
        }

        Id = Guid.NewGuid();
        ProductId = productId;
        OperationId = operationId;
        Type = type;
        Quantity = quantity;
        QuantityAfter = quantityAfter;
        CreatedAtUtc = DateTime.UtcNow;
        CreatedByUserId = createdByUserId;
        ExitReason = exitReason;
        CompensatesMovementId = compensatesMovementId;
        Justification = justification?.Trim();
    }

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    public Guid OperationId { get; private set; }

    public StockMovementType Type { get; private set; }

    public int Quantity { get; private set; }

    public int QuantityAfter { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public Guid? CreatedByUserId { get; private set; }

    public StockExitReason? ExitReason { get; private set; }

    public Guid? CompensatesMovementId { get; private set; }

    public string? Justification { get; private set; }

    public static StockMovement CreateInitial(
        Guid productId,
        int quantity,
        Guid? createdByUserId = null)
    {
        if (createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("O usuário autenticado é inválido.", nameof(createdByUserId));
        }

        return new StockMovement(
            productId,
            Guid.NewGuid(),
            StockMovementType.SaldoInicial,
            quantity,
            quantity,
            createdByUserId,
            exitReason: null,
            compensatesMovementId: null,
            justification: null);
    }

    public static StockMovement Create(
        Guid productId,
        Guid operationId,
        StockMovementType type,
        int quantity,
        int quantityAfter,
        Guid createdByUserId,
        StockExitReason? exitReason = null,
        Guid? compensatesMovementId = null,
        string? justification = null)
    {
        ValidateChangeRequest(
            productId,
            operationId,
            type,
            quantity,
            exitReason,
            compensatesMovementId,
            justification);

        if (createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("O usuário autenticado é obrigatório.", nameof(createdByUserId));
        }

        return new StockMovement(
            productId,
            operationId,
            type,
            quantity,
            quantityAfter,
            createdByUserId,
            exitReason,
            compensatesMovementId,
            justification);
    }

    public static void ValidateChangeRequest(
        Guid productId,
        Guid operationId,
        StockMovementType type,
        int quantity,
        StockExitReason? exitReason = null,
        Guid? compensatesMovementId = null,
        string? justification = null)
    {
        if (productId == Guid.Empty)
        {
            throw new ArgumentException("O produto é obrigatório.", nameof(productId));
        }

        if (operationId == Guid.Empty)
        {
            throw new ArgumentException("O identificador da operação é obrigatório.", nameof(operationId));
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), "O tipo de movimento não é válido.");
        }

        if (type is not StockMovementType.Entrada and
            not StockMovementType.Retirada and
            not StockMovementType.AjusteCompensatorio)
        {
            throw new ArgumentOutOfRangeException(
                nameof(type),
                "O tipo de movimento não pode ser saldo inicial.");
        }

        if (type == StockMovementType.Entrada && quantity <= 0 ||
            type == StockMovementType.Retirada && quantity <= 0 ||
            type == StockMovementType.AjusteCompensatorio &&
            (quantity == 0 || quantity == int.MinValue))
        {
            throw new ArgumentOutOfRangeException(
                nameof(quantity),
                "A quantidade de entrada/saída precisa ser positiva e o ajuste não pode ser zero.");
        }

        if (type == StockMovementType.Retirada &&
            (exitReason is null || !Enum.IsDefined(exitReason.Value)))
        {
            throw new ArgumentException("Uma retirada exige um motivo válido.", nameof(exitReason));
        }

        if (type != StockMovementType.Retirada && exitReason is not null)
        {
            throw new ArgumentException(
                "Somente retiradas podem ter motivo de saída.",
                nameof(exitReason));
        }

        if (type == StockMovementType.AjusteCompensatorio &&
            (compensatesMovementId is null ||
             compensatesMovementId == Guid.Empty ||
             string.IsNullOrWhiteSpace(justification)))
        {
            throw new ArgumentException(
                "O ajuste compensatório exige movimento de origem e justificativa.",
                nameof(compensatesMovementId));
        }

        if (type != StockMovementType.AjusteCompensatorio &&
            (compensatesMovementId is not null || justification is not null))
        {
            throw new ArgumentException(
                "Somente ajustes compensatórios podem indicar movimento de origem.",
                nameof(compensatesMovementId));
        }
    }

    public bool Matches(
        Guid productId,
        StockMovementType type,
        int quantity,
        StockExitReason? exitReason,
        Guid? compensatesMovementId,
        string? justification)
    {
        return ProductId == productId &&
               Type == type &&
               Quantity == quantity &&
               ExitReason == exitReason &&
               CompensatesMovementId == compensatesMovementId &&
               Justification == justification?.Trim();
    }
}
