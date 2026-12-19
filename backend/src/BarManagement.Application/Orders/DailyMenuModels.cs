using BarManagement.Domain.Orders;

namespace BarManagement.Application.Orders;

public sealed record DailyMenuItemWrite(
    Guid DishId,
    int DisplayOrder,
    bool IsAvailable,
    decimal? PriceOverride);

public sealed record DailyMenuOperationResult(
    DailyMenuOperationStatus Status,
    DailyMenu? Menu = null);

public enum DailyMenuOperationStatus
{
    Success,
    NotFound,
    AlreadyPublished,
    Conflict,
    InvalidDish,
    NoItems
}
