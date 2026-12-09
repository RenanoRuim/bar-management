using BarManagement.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace BarManagement.Infrastructure.Persistence;

internal sealed record StockBalanceUpdateResult(bool Updated, int? Quantity);

internal static class StockBalanceUpdater
{
    public static async Task<StockBalanceUpdateResult> ApplyAsync(
        BarManagementDbContext dbContext,
        Guid productId,
        StockSector sector,
        StockMovementType type,
        int quantity,
        CancellationToken cancellationToken)
    {
        var activeProduct = dbContext.Products
            .Where(product => product.Id == productId &&
                              product.IsActive &&
                              product.Sector == sector);

        var affectedRows = type switch
        {
            StockMovementType.Entrada => await activeProduct
                .Where(product => product.Quantity <= int.MaxValue - quantity)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        product => product.Quantity,
                        product => product.Quantity + quantity),
                    cancellationToken),
            StockMovementType.Retirada => await activeProduct
                .Where(product => product.Quantity >= quantity)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        product => product.Quantity,
                        product => product.Quantity - quantity),
                    cancellationToken),
            StockMovementType.AjusteCompensatorio when quantity > 0 => await activeProduct
                .Where(product => product.Quantity <= int.MaxValue - quantity)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        product => product.Quantity,
                        product => product.Quantity + quantity),
                    cancellationToken),
            StockMovementType.AjusteCompensatorio => await activeProduct
                .Where(product => product.Quantity >= -quantity)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        product => product.Quantity,
                        product => product.Quantity + quantity),
                    cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        if (affectedRows == 0)
        {
            var currentQuantity = await activeProduct
                .Select(product => (int?)product.Quantity)
                .FirstOrDefaultAsync(cancellationToken);
            return new StockBalanceUpdateResult(false, currentQuantity);
        }

        var quantityAfter = await activeProduct
            .Select(product => product.Quantity)
            .SingleAsync(cancellationToken);
        return new StockBalanceUpdateResult(true, quantityAfter);
    }
}
