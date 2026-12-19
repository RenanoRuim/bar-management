using BarManagement.Domain.Orders;

namespace BarManagement.Application.Orders;

public interface IDailyMenuRepository
{
    Task<DailyMenu?> GetAsync(
        DateOnly menuDate,
        CancellationToken cancellationToken);

    Task<DailyMenuOperationResult> SaveDraftAsync(
        DateOnly menuDate,
        IReadOnlyList<DailyMenuItemWrite> items,
        Guid createdByUserId,
        CancellationToken cancellationToken);

    Task<DailyMenuOperationResult> PublishAsync(
        DateOnly menuDate,
        Guid publishedByUserId,
        CancellationToken cancellationToken);

    Task<DailyMenuOperationResult> SetItemAvailabilityAsync(
        DateOnly menuDate,
        Guid dishId,
        bool isAvailable,
        Guid changedByUserId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DailyMenu>> GetRecentAsync(
        int take,
        CancellationToken cancellationToken);

    Task<DailyMenuOperationResult> CopyAsync(
        DateOnly sourceDate,
        DateOnly targetDate,
        Guid createdByUserId,
        CancellationToken cancellationToken);
}
