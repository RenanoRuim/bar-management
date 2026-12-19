using BarManagement.Domain.Orders;

namespace BarManagement.Application.Orders;

public sealed class DailyMenuService : IDailyMenuService
{
    private readonly IDailyMenuRepository _repository;

    public DailyMenuService(IDailyMenuRepository repository)
    {
        _repository = repository;
    }

    public Task<DailyMenu?> GetAsync(
        DateOnly menuDate,
        CancellationToken cancellationToken)
    {
        return _repository.GetAsync(menuDate, cancellationToken);
    }

    public Task<DailyMenuOperationResult> SaveDraftAsync(
        DateOnly menuDate,
        IReadOnlyList<DailyMenuItemWrite> items,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            throw new ArgumentException(
                "O cardapio precisa conter pelo menos um prato.");
        }

        if (items.Select(item => item.DishId).Distinct().Count() != items.Count)
        {
            throw new ArgumentException(
                "O mesmo prato nao pode aparecer mais de uma vez.");
        }

        if (items.Any(item => item.DisplayOrder < 0))
        {
            throw new ArgumentException(
                "A ordem dos pratos nao pode ser negativa.");
        }

        return _repository.SaveDraftAsync(
            menuDate,
            items,
            createdByUserId,
            cancellationToken);
    }

    public Task<DailyMenuOperationResult> PublishAsync(
        DateOnly menuDate,
        Guid publishedByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.PublishAsync(
            menuDate,
            publishedByUserId,
            cancellationToken);
    }

    public Task<DailyMenuOperationResult> SetItemAvailabilityAsync(
        DateOnly menuDate,
        Guid dishId,
        bool isAvailable,
        Guid changedByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.SetItemAvailabilityAsync(
            menuDate,
            dishId,
            isAvailable,
            changedByUserId,
            cancellationToken);
    }

    public Task<IReadOnlyList<DailyMenu>> GetRecentAsync(
        int take,
        CancellationToken cancellationToken)
    {
        if (take is < 1 or > 30)
        {
            throw new ArgumentOutOfRangeException(
                nameof(take),
                "Informe um limite entre 1 e 30.");
        }

        return _repository.GetRecentAsync(take, cancellationToken);
    }

    public Task<DailyMenuOperationResult> CopyAsync(
        DateOnly sourceDate,
        DateOnly targetDate,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        return _repository.CopyAsync(
            sourceDate,
            targetDate,
            createdByUserId,
            cancellationToken);
    }
}
