using BarManagement.Domain.Products;

namespace BarManagement.Application.Products;

public sealed class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;

    public ProductService(IProductRepository productRepository)
    {
        _productRepository = productRepository;
    }

    public Task<IReadOnlyList<Product>> GetAllAsync(
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return _productRepository.GetAllAsync(sector, cancellationToken);
    }

    public Task<Product?> GetByIdAsync(
        Guid id,
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return _productRepository.GetByIdAsync(id, sector, cancellationToken);
    }

    public async Task<Product> CreateAsync(
        string name,
        int quantity,
        StockSector sector,
        decimal? salePrice,
        ProductType? type,
        Guid createdByUserId,
        CancellationToken cancellationToken,
        string? imageUrl = null)
    {
        var product = new Product(name, quantity, sector, salePrice, type, imageUrl);
        await _productRepository.AddAsync(product, createdByUserId, cancellationToken);

        return product;
    }

    public Task<Product?> UpdateDetailsAsync(
        Guid id,
        string name,
        decimal? salePrice,
        ProductType? type,
        StockSector sector,
        CancellationToken cancellationToken,
        string? imageUrl = null)
    {
        return _productRepository.UpdateDetailsAsync(
            id,
            name,
            salePrice,
            type,
            sector,
            imageUrl,
            cancellationToken);
    }

    public Task<Product?> UpdateImageAsync(
        Guid id,
        StockSector sector,
        string? imageUrl,
        CancellationToken cancellationToken)
    {
        return _productRepository.UpdateImageAsync(id, sector, imageUrl, cancellationToken);
    }

    public Task<bool> DeactivateAsync(
        Guid id,
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return _productRepository.DeactivateAsync(id, sector, cancellationToken);
    }

    public Task<IReadOnlyList<StockMovement>?> GetMovementsAsync(
        Guid productId,
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return _productRepository.GetMovementsAsync(productId, sector, cancellationToken);
    }

    public Task<StockChangeResult> AddStockAsync(
        Guid productId,
        Guid operationId,
        int quantity,
        StockSector sector,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        StockMovement.ValidateChangeRequest(
            productId,
            operationId,
            StockMovementType.Entrada,
            quantity);

        return _productRepository.ApplyStockChangeAsync(
            productId,
            operationId,
            StockMovementType.Entrada,
            quantity,
            sector,
            createdByUserId,
            null,
            null,
            null,
            cancellationToken);
    }

    public Task<StockChangeResult> WithdrawStockAsync(
        Guid productId,
        Guid operationId,
        int quantity,
        StockSector sector,
        StockExitReason reason,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        StockMovement.ValidateChangeRequest(
            productId,
            operationId,
            StockMovementType.Retirada,
            quantity,
            reason);

        return _productRepository.ApplyStockChangeAsync(
            productId,
            operationId,
            StockMovementType.Retirada,
            quantity,
            sector,
            createdByUserId,
            reason,
            null,
            null,
            cancellationToken);
    }

    public Task<IReadOnlyList<InternalConsumptionReview>> GetPendingReviewsAsync(
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return _productRepository.GetPendingReviewsAsync(sector, cancellationToken);
    }

    public Task<IReadOnlyList<InternalConsumptionReview>> GetRejectedReviewsAsync(
        StockSector sector,
        CancellationToken cancellationToken)
    {
        return _productRepository.GetRejectedReviewsAsync(sector, cancellationToken);
    }

    public Task<bool> ReviewConsumptionAsync(
        Guid reviewId,
        StockSector sector,
        Guid reviewerUserId,
        bool approved,
        string reason,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return _productRepository.ReviewConsumptionAsync(
            reviewId,
            sector,
            reviewerUserId,
            approved,
            reason,
            cancellationToken);
    }

    public Task<StockChangeResult> CompensateStockAsync(
        Guid productId,
        Guid operationId,
        Guid compensatesMovementId,
        int delta,
        string justification,
        StockSector sector,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        StockMovement.ValidateChangeRequest(
            productId,
            operationId,
            StockMovementType.AjusteCompensatorio,
            delta,
            compensatesMovementId: compensatesMovementId,
            justification: justification);
        return _productRepository.ApplyStockChangeAsync(
            productId,
            operationId,
            StockMovementType.AjusteCompensatorio,
            delta,
            sector,
            createdByUserId,
            null,
            compensatesMovementId,
            justification,
            cancellationToken);
    }
}
