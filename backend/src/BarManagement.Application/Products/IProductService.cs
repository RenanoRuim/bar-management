using BarManagement.Domain.Products;

namespace BarManagement.Application.Products;

public interface IProductService
{
    Task<IReadOnlyList<Product>> GetAllAsync(
        StockSector sector,
        CancellationToken cancellationToken);

    Task<Product?> GetByIdAsync(Guid id, StockSector sector, CancellationToken cancellationToken);

    Task<Product> CreateAsync(
        string name,
        int quantity,
        StockSector sector,
        decimal? salePrice,
        ProductType? type,
        Guid createdByUserId,
        CancellationToken cancellationToken,
        string? imageUrl = null);

    Task<Product?> UpdateDetailsAsync(
        Guid id,
        string name,
        decimal? salePrice,
        ProductType? type,
        StockSector sector,
        CancellationToken cancellationToken,
        string? imageUrl = null);

    Task<Product?> UpdateImageAsync(
        Guid id,
        StockSector sector,
        string? imageUrl,
        CancellationToken cancellationToken);

    Task<bool> DeactivateAsync(Guid id, StockSector sector, CancellationToken cancellationToken);

    Task<IReadOnlyList<StockMovement>?> GetMovementsAsync(
        Guid productId,
        StockSector sector,
        CancellationToken cancellationToken);

    Task<StockChangeResult> AddStockAsync(
        Guid productId,
        Guid operationId,
        int quantity,
        StockSector sector,
        Guid createdByUserId,
        CancellationToken cancellationToken);

    Task<StockChangeResult> WithdrawStockAsync(
        Guid productId,
        Guid operationId,
        int quantity,
        StockSector sector,
        StockExitReason reason,
        Guid createdByUserId,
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

    Task<StockChangeResult> CompensateStockAsync(
        Guid productId,
        Guid operationId,
        Guid compensatesMovementId,
        int delta,
        string justification,
        StockSector sector,
        Guid createdByUserId,
        CancellationToken cancellationToken);
}
