using BarManagement.Domain.Products;

namespace BarManagement.Application.Products;

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetAllAsync(
        StockSector sector,
        CancellationToken cancellationToken);

    Task<Product?> GetByIdAsync(
        Guid id,
        StockSector sector,
        CancellationToken cancellationToken);

    Task AddAsync(
        Product product,
        Guid createdByUserId,
        CancellationToken cancellationToken);

    Task<Product?> UpdateDetailsAsync(
        Guid id,
        string name,
        decimal? salePrice,
        ProductType? type,
        StockSector sector,
        string? imageUrl,
        CancellationToken cancellationToken);

    Task<Product?> UpdateImageAsync(
        Guid id,
        StockSector sector,
        string? imageUrl,
        CancellationToken cancellationToken);

    Task<bool> DeactivateAsync(
        Guid id,
        StockSector sector,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<StockMovement>?> GetMovementsAsync(
        Guid productId,
        StockSector sector,
        CancellationToken cancellationToken);

    Task<StockChangeResult> ApplyStockChangeAsync(
        Guid productId,
        Guid operationId,
        StockMovementType type,
        int quantity,
        StockSector sector,
        Guid createdByUserId,
        StockExitReason? exitReason,
        Guid? compensatesMovementId,
        string? justification,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<InternalConsumptionReview>> GetPendingReviewsAsync(
        StockSector sector,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<InternalConsumptionReview>> GetRejectedReviewsAsync(
        StockSector sector,
        CancellationToken cancellationToken);

    Task<bool> ReviewConsumptionAsync(
        Guid reviewId,
        StockSector sector,
        Guid reviewerUserId,
        bool approved,
        string reason,
        CancellationToken cancellationToken);
}
