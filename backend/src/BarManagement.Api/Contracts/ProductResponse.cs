using BarManagement.Domain.Products;

namespace BarManagement.Api.Contracts;

public sealed record ProductResponse(
    Guid Id,
    string Name,
    int Quantity,
    decimal? SalePrice,
    ProductType? Type,
    StockSector Sector = StockSector.Bar,
    string? ImageUrl = null);
