using BarManagement.Domain.Products;
using Xunit;

namespace BarManagement.Tests.Products;

public sealed class StockMovementTests
{
    [Fact]
    public void Records_stock_change_and_resulting_balance()
    {
        var productId = Guid.NewGuid();
        var operationId = Guid.NewGuid();

        var movement = StockMovement.Create(
            productId,
            operationId,
            StockMovementType.Retirada,
            1,
            0,
            Guid.NewGuid(),
            StockExitReason.Perda);

        Assert.Equal(productId, movement.ProductId);
        Assert.Equal(operationId, movement.OperationId);
        Assert.Equal(StockMovementType.Retirada, movement.Type);
        Assert.Equal(1, movement.Quantity);
        Assert.Equal(0, movement.QuantityAfter);
        Assert.Equal(StockExitReason.Perda, movement.ExitReason);
    }

    [Fact]
    public void Compensating_adjustments_allow_signed_deltas_and_require_a_source()
    {
        var sourceMovementId = Guid.NewGuid();
        var movement = StockMovement.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            StockMovementType.AjusteCompensatorio,
            2,
            7,
            Guid.NewGuid(),
            compensatesMovementId: sourceMovementId,
            justification: "Correção autorizada");

        Assert.Equal(2, movement.Quantity);
        Assert.Equal(sourceMovementId, movement.CompensatesMovementId);
        Assert.Equal("Correção autorizada", movement.Justification);
    }

    [Fact]
    public void Rejects_withdrawal_without_reason()
    {
        Assert.Throws<ArgumentException>(() => StockMovement.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            StockMovementType.Retirada,
            1,
            0,
            Guid.NewGuid()));
    }

    [Fact]
    public void Rejects_unknown_withdrawal_reason()
    {
        Assert.Throws<ArgumentException>(() => StockMovement.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            StockMovementType.Retirada,
            1,
            0,
            Guid.NewGuid(),
            (StockExitReason)99));
    }

    [Fact]
    public void Rejects_empty_operation_id()
    {
        Assert.Throws<ArgumentException>(() => StockMovement.Create(
            Guid.NewGuid(),
            Guid.Empty,
            StockMovementType.Entrada,
            1,
            1,
            Guid.NewGuid()));
    }
}
