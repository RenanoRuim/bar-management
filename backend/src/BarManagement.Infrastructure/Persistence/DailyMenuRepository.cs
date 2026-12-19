using BarManagement.Application.Orders;
using BarManagement.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BarManagement.Infrastructure.Persistence;

public sealed class DailyMenuRepository : IDailyMenuRepository
{
    private readonly BarManagementDbContext _dbContext;

    public DailyMenuRepository(BarManagementDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<DailyMenu?> GetAsync(
        DateOnly menuDate,
        CancellationToken cancellationToken)
    {
        return _dbContext.DailyMenus
            .AsNoTracking()
            .Include(menu => menu.Items)
            .FirstOrDefaultAsync(
                menu => menu.MenuDate == menuDate,
                cancellationToken);
    }

    public async Task<DailyMenuOperationResult> SaveDraftAsync(
        DateOnly menuDate,
        IReadOnlyList<DailyMenuItemWrite> items,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        try
        {
            var menu = await _dbContext.DailyMenus
                .Include(candidate => candidate.Items)
                .FirstOrDefaultAsync(
                    candidate => candidate.MenuDate == menuDate,
                    cancellationToken);
            if (menu is null)
            {
                menu = DailyMenu.Create(menuDate, createdByUserId);
                await _dbContext.DailyMenus.AddAsync(menu, cancellationToken);
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            else if (menu.Status == DailyMenuStatus.Publicado)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new DailyMenuOperationResult(
                    DailyMenuOperationStatus.AlreadyPublished,
                    menu);
            }

            var dishIds = items.Select(item => item.DishId).ToArray();
            var dishes = await _dbContext.MenuDishes
                .Where(dish => dishIds.Contains(dish.Id) && dish.IsActive)
                .ToDictionaryAsync(dish => dish.Id, cancellationToken);
            if (dishes.Count != dishIds.Length)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new DailyMenuOperationResult(
                    DailyMenuOperationStatus.InvalidDish);
            }

            var existing = menu.Items.ToDictionary(item => item.DishId);
            foreach (var write in items)
            {
                var dish = dishes[write.DishId];
                if (existing.TryGetValue(write.DishId, out var item))
                {
                    item.UpdateDraft(
                        write.PriceOverride ?? dish.SalePrice,
                        write.DisplayOrder,
                        write.IsAvailable);
                }
                else
                {
                    await _dbContext.DailyMenuItems.AddAsync(
                        DailyMenuItem.Create(
                            menu.Id,
                            dish.Id,
                            dish.Name,
                            write.PriceOverride ?? dish.SalePrice,
                            write.DisplayOrder,
                            write.IsAvailable),
                        cancellationToken);
                }
            }

            var requestedIds = dishIds.ToHashSet();
            foreach (var item in menu.Items.Where(item => !requestedIds.Contains(item.DishId)).ToList())
            {
                _dbContext.DailyMenuItems.Remove(item);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return await GetAsync(menuDate, cancellationToken) is { } saved
                ? new DailyMenuOperationResult(
                    DailyMenuOperationStatus.Success,
                    saved)
                : new DailyMenuOperationResult(
                    DailyMenuOperationStatus.NotFound);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            var existing = await GetAsync(menuDate, cancellationToken);
            return new DailyMenuOperationResult(
                DailyMenuOperationStatus.Conflict,
                existing);
        }
    }

    public async Task<DailyMenuOperationResult> PublishAsync(
        DateOnly menuDate,
        Guid publishedByUserId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        var menu = await _dbContext.DailyMenus
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(
                candidate => candidate.MenuDate == menuDate,
                cancellationToken);
        if (menu is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new DailyMenuOperationResult(
                DailyMenuOperationStatus.NotFound);
        }

        if (menu.Status == DailyMenuStatus.Publicado)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new DailyMenuOperationResult(
                DailyMenuOperationStatus.AlreadyPublished,
                menu);
        }

        if (menu.Items.Count == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new DailyMenuOperationResult(
                DailyMenuOperationStatus.NoItems);
        }

        menu.Publish(publishedByUserId);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(menuDate, cancellationToken) is { } published
            ? new DailyMenuOperationResult(
                DailyMenuOperationStatus.Success,
                published)
            : new DailyMenuOperationResult(
                DailyMenuOperationStatus.NotFound);
    }

    public async Task<DailyMenuOperationResult> SetItemAvailabilityAsync(
        DateOnly menuDate,
        Guid dishId,
        bool isAvailable,
        Guid changedByUserId,
        CancellationToken cancellationToken)
    {
        if (changedByUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "O usuario autenticado e obrigatorio.");
        }

        var menu = await _dbContext.DailyMenus
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(
                candidate => candidate.MenuDate == menuDate,
                cancellationToken);
        if (menu is null)
        {
            return new DailyMenuOperationResult(
                DailyMenuOperationStatus.NotFound);
        }

        var item = menu.Items.FirstOrDefault(candidate => candidate.DishId == dishId);
        if (item is null)
        {
            return new DailyMenuOperationResult(
                DailyMenuOperationStatus.InvalidDish);
        }

        item.SetAvailability(isAvailable);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await GetAsync(menuDate, cancellationToken) is { } updated
            ? new DailyMenuOperationResult(
                DailyMenuOperationStatus.Success,
                updated)
            : new DailyMenuOperationResult(
                DailyMenuOperationStatus.NotFound);
    }

    public async Task<IReadOnlyList<DailyMenu>> GetRecentAsync(
        int take,
        CancellationToken cancellationToken)
    {
        return await _dbContext.DailyMenus
            .AsNoTracking()
            .Include(menu => menu.Items)
            .OrderByDescending(menu => menu.MenuDate)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<DailyMenuOperationResult> CopyAsync(
        DateOnly sourceDate,
        DateOnly targetDate,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        var targetExists = await _dbContext.DailyMenus
            .AnyAsync(menu => menu.MenuDate == targetDate, cancellationToken);
        if (targetExists)
        {
            return new DailyMenuOperationResult(
                DailyMenuOperationStatus.Conflict);
        }

        var source = await _dbContext.DailyMenus
            .AsNoTracking()
            .Include(menu => menu.Items)
            .FirstOrDefaultAsync(
                menu => menu.MenuDate == sourceDate,
                cancellationToken);
        if (source is null)
        {
            return new DailyMenuOperationResult(
                DailyMenuOperationStatus.NotFound);
        }

        var sourceDishIds = source.Items
            .Select(item => item.DishId)
            .Distinct()
            .ToArray();
        var activeDishIds = (await _dbContext.MenuDishes
            .AsNoTracking()
            .Where(dish => sourceDishIds.Contains(dish.Id) && dish.IsActive)
            .Select(dish => dish.Id)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        var target = DailyMenu.Create(targetDate, createdByUserId);
        await _dbContext.DailyMenus.AddAsync(target, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var sourceItem in source.Items
                     .Where(item => activeDishIds.Contains(item.DishId))
                     .OrderBy(item => item.DisplayOrder))
        {
            await _dbContext.DailyMenuItems.AddAsync(
                DailyMenuItem.Create(
                    target.Id,
                    sourceItem.DishId,
                    sourceItem.DishName,
                    sourceItem.Price,
                    sourceItem.DisplayOrder,
                    sourceItem.IsAvailable),
                cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(targetDate, cancellationToken) is { } copied
            ? new DailyMenuOperationResult(
                DailyMenuOperationStatus.Success,
                copied)
            : new DailyMenuOperationResult(
                DailyMenuOperationStatus.NotFound);
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
    }
}
