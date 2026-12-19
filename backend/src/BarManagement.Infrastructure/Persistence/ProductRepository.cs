using BarManagement.Application.Products;
using BarManagement.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BarManagement.Infrastructure.Persistence;

public sealed class ProductRepository : IProductRepository
{
    private readonly BarManagementDbContext _dbContext;

    public ProductRepository(BarManagementDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Product>> GetAllAsync(
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return await _dbContext.Products
            .AsNoTracking()
            .Where(product => product.IsActive && product.Sector == sector)
            .OrderBy(product => product.Name)
            .ToListAsync(cancellationToken);
    }

    public Task<Product?> GetByIdAsync(
        Guid id,
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return _dbContext.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(
                product => product.Id == id && product.IsActive && product.Sector == sector,
                cancellationToken);
    }

    public async Task AddAsync(
        Product product,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        await _dbContext.Products.AddAsync(product, cancellationToken);
        await _dbContext.StockMovements.AddAsync(
            StockMovement.CreateInitial(product.Id, product.Quantity, createdByUserId),
            cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<Product?> UpdateDetailsAsync(
        Guid id,
        string name,
        decimal? salePrice,
        ProductType? type,
        StockSector sector,
        string? imageUrl,
        CancellationToken cancellationToken)
    {
        var product = await _dbContext.Products
            .FirstOrDefaultAsync(
                item => item.Id == id && item.IsActive && item.Sector == sector,
                cancellationToken);

        if (product is null)
        {
            return null;
        }

        product.UpdateDetails(name, salePrice, type, imageUrl);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return product;
    }

    public async Task<Product?> UpdateImageAsync(
        Guid id,
        StockSector sector,
        string? imageUrl,
        CancellationToken cancellationToken)
    {
        var product = await _dbContext.Products
            .FirstOrDefaultAsync(
                item => item.Id == id && item.IsActive && item.Sector == sector,
                cancellationToken);

        if (product is null)
        {
            return null;
        }

        product.SetImageUrl(imageUrl);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return product;
    }

    public async Task<bool> DeactivateAsync(
        Guid id,
        StockSector sector,
        CancellationToken cancellationToken)
    {
        var product = await _dbContext.Products
            .FirstOrDefaultAsync(
                item => item.Id == id && item.IsActive && item.Sector == sector,
                cancellationToken);

        if (product is null)
        {
            return false;
        }

        product.Deactivate();
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<IReadOnlyList<StockMovement>?> GetMovementsAsync(
        Guid productId,
        StockSector sector,
        CancellationToken cancellationToken)
    {
        var productIsActive = await _dbContext.Products
            .AnyAsync(
                product => product.Id == productId &&
                           product.IsActive &&
                           product.Sector == sector,
                cancellationToken);

        if (!productIsActive)
        {
            return null;
        }

        return await _dbContext.StockMovements
            .AsNoTracking()
            .Where(movement => movement.ProductId == productId)
            .OrderByDescending(movement => movement.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<StockChangeResult> ApplyStockChangeAsync(
        Guid productId,
        Guid operationId,
        StockMovementType type,
        int quantity,
        StockSector sector,
        Guid createdByUserId,
        StockExitReason? exitReason,
        Guid? compensatesMovementId,
        string? justification,
        CancellationToken cancellationToken)
    {
        var previousMovement = await FindByOperationIdAsync(operationId, cancellationToken);
        if (previousMovement is not null)
        {
            return await GetReplayResultForSectorAsync(
                previousMovement,
                productId,
                type,
                quantity,
                sector,
                exitReason,
                compensatesMovementId,
                justification,
                cancellationToken);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        StockMovement? movement = null;

        try
        {
            if (compensatesMovementId is not null)
            {
                var compensableMovementExists = await _dbContext.StockMovements
                    .AnyAsync(
                        original =>
                            original.Id == compensatesMovementId &&
                            original.ProductId == productId &&
                            (original.Type == StockMovementType.Retirada &&
                             original.ExitReason == StockExitReason.Venda ||
                             _dbContext.InternalConsumptionReviews.Any(
                                 review => review.MovementId == original.Id &&
                                           review.Status == InternalConsumptionReviewStatus.Rejeitado)),
                        cancellationToken);
                if (!compensableMovementExists)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new StockChangeResult(StockChangeStatus.OperationIdConflict);
                }
            }

            var balance = await StockBalanceUpdater.ApplyAsync(
                _dbContext,
                productId,
                sector,
                type,
                quantity,
                cancellationToken);
            if (!balance.Updated)
            {
                var existingMovement = await FindByOperationIdAsync(
                    operationId,
                    cancellationToken);
                if (existingMovement is not null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return await GetReplayResultForSectorAsync(
                        existingMovement,
                        productId,
                        type,
                        quantity,
                        sector,
                        exitReason,
                        compensatesMovementId,
                        justification,
                        cancellationToken);
                }

                await transaction.RollbackAsync(cancellationToken);

                if (balance.Quantity is null)
                {
                    return new StockChangeResult(StockChangeStatus.ProductNotFound);
                }

                if (type == StockMovementType.Retirada ||
                    type == StockMovementType.AjusteCompensatorio && quantity < 0)
                {
                    return new StockChangeResult(
                        StockChangeStatus.InsufficientStock,
                        CurrentQuantity: balance.Quantity);
                }

                return new StockChangeResult(
                    StockChangeStatus.QuantityLimitExceeded,
                    CurrentQuantity: balance.Quantity);
            }

            var quantityAfter = balance.Quantity!.Value;

            movement = StockMovement.Create(
                productId,
                operationId,
                type,
                quantity,
                quantityAfter,
                createdByUserId,
                exitReason,
                compensatesMovementId,
                justification);
            await _dbContext.StockMovements.AddAsync(movement, cancellationToken);
            if (exitReason == StockExitReason.ConsumoInterno)
            {
                await _dbContext.InternalConsumptionReviews.AddAsync(
                    InternalConsumptionReview.Create(movement.Id),
                    cancellationToken);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new StockChangeResult(
                StockChangeStatus.Applied,
                movement,
                quantityAfter);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            await transaction.RollbackAsync(cancellationToken);

            if (movement is not null)
            {
                _dbContext.Entry(movement).State = EntityState.Detached;
            }

            var existingMovement = await FindByOperationIdAsync(
                operationId,
                cancellationToken);
            if (existingMovement is null)
            {
                throw;
            }

            return await GetReplayResultForSectorAsync(
                existingMovement,
                productId,
                type,
                quantity,
                sector,
                exitReason,
                compensatesMovementId,
                justification,
                cancellationToken);
        }
    }

    public async Task<IReadOnlyList<InternalConsumptionReview>> GetPendingReviewsAsync(
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return await _dbContext.InternalConsumptionReviews
            .AsNoTracking()
            .Include(review => review.Movement)
            .Where(review =>
                review.Status == InternalConsumptionReviewStatus.Pendente &&
                _dbContext.StockMovements.Any(
                    movement => movement.Id == review.MovementId &&
                                _dbContext.Products.Any(
                                    product => product.Id == movement.ProductId &&
                                              product.Sector == sector)))
            .OrderBy(review => review.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<InternalConsumptionReview>> GetRejectedReviewsAsync(
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return await _dbContext.InternalConsumptionReviews
            .AsNoTracking()
            .Include(review => review.Movement)
            .Where(review =>
                review.Status == InternalConsumptionReviewStatus.Rejeitado &&
                _dbContext.StockMovements.Any(
                    movement => movement.Id == review.MovementId &&
                                _dbContext.Products.Any(
                                    product => product.Id == movement.ProductId &&
                                              product.Sector == sector)))
            .OrderByDescending(review => review.ReviewedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ReviewConsumptionAsync(
        Guid reviewId,
        StockSector sector,
        Guid reviewerUserId,
        bool approved,
        string reason,
        CancellationToken cancellationToken)
    {
        var targetStatus = approved
            ? InternalConsumptionReviewStatus.Aprovado
            : InternalConsumptionReviewStatus.Rejeitado;
        var now = DateTime.UtcNow;
        var affected = await _dbContext.InternalConsumptionReviews
            .Where(review =>
                review.Id == reviewId &&
                review.Status == InternalConsumptionReviewStatus.Pendente &&
                _dbContext.StockMovements.Any(
                    movement => movement.Id == review.MovementId &&
                                _dbContext.Products.Any(
                                    product => product.Id == movement.ProductId &&
                                              product.Sector == sector)))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(review => review.Status, targetStatus)
                    .SetProperty(review => review.ReviewedAtUtc, now)
                    .SetProperty(review => review.ReviewedByUserId, reviewerUserId)
                    .SetProperty(review => review.ReviewReason, reason.Trim()),
                cancellationToken);

        return affected > 0;
    }

    private Task<StockMovement?> FindByOperationIdAsync(
        Guid operationId,
        CancellationToken cancellationToken)
    {
        return _dbContext.StockMovements
            .AsNoTracking()
            .SingleOrDefaultAsync(
                movement => movement.OperationId == operationId,
                cancellationToken);
    }

    private async Task<StockChangeResult> GetReplayResultForSectorAsync(
        StockMovement existingMovement,
        Guid productId,
        StockMovementType type,
        int quantity,
        StockSector sector,
        StockExitReason? exitReason,
        Guid? compensatesMovementId,
        string? justification,
        CancellationToken cancellationToken)
    {
        if (existingMovement.ProductId != productId)
        {
            return new StockChangeResult(StockChangeStatus.OperationIdConflict);
        }

        var productIsInSector = await _dbContext.Products.AnyAsync(
            product => product.Id == productId && product.Sector == sector,
            cancellationToken);
        if (!productIsInSector)
        {
            return new StockChangeResult(StockChangeStatus.ProductNotFound);
        }

        return GetReplayResult(
            existingMovement,
            productId,
            type,
            quantity,
            exitReason,
            compensatesMovementId,
            justification);
    }

    private static StockChangeResult GetReplayResult(
        StockMovement existingMovement,
        Guid productId,
        StockMovementType type,
        int quantity,
        StockExitReason? exitReason,
        Guid? compensatesMovementId,
        string? justification)
    {
        if (!existingMovement.Matches(
                productId,
                type,
                quantity,
                exitReason,
                compensatesMovementId,
                justification))
        {
            return new StockChangeResult(StockChangeStatus.OperationIdConflict);
        }

        return new StockChangeResult(
            StockChangeStatus.AlreadyApplied,
            existingMovement,
            existingMovement.QuantityAfter);
    }
}
