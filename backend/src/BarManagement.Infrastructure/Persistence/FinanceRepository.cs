using BarManagement.Application.Finance;
using BarManagement.Domain.Finance;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BarManagement.Infrastructure.Persistence;

public sealed class FinanceRepository : IFinanceRepository
{
    private readonly BarManagementDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public FinanceRepository(
        BarManagementDbContext dbContext,
        TimeProvider? timeProvider = null)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<FinancialCategory>> GetCategoriesAsync(
        FinancialCategoryKind? kind,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.FinancialCategories.AsNoTracking().Where(
            category => category.IsActive);
        if (kind is not null)
        {
            query = query.Where(category => category.Kind == kind);
        }

        return await query.OrderBy(category => category.Name).ToListAsync(cancellationToken);
    }

    public Task<FinancialCategory?> GetCategoryAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return _dbContext.FinancialCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(
                category => category.Id == id && category.IsActive,
                cancellationToken);
    }

    public async Task<FinancialCategory> CreateCategoryAsync(
        string name,
        FinancialCategoryKind kind,
        CancellationToken cancellationToken)
    {
        var category = FinancialCategory.Create(name, kind);
        await _dbContext.FinancialCategories.AddAsync(category, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return category;
    }

    public async Task<FinancialCategory?> UpdateCategoryAsync(
        Guid id,
        string name,
        CancellationToken cancellationToken)
    {
        var category = await _dbContext.FinancialCategories.FirstOrDefaultAsync(
            item => item.Id == id && item.IsActive,
            cancellationToken);
        if (category is null)
        {
            return null;
        }

        category.Rename(name);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return category;
    }

    public async Task<FinanceOperationStatus> DeactivateCategoryAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (id == FinancialCategory.DefaultSalesRevenueCategoryId)
        {
            var defaultExists = await _dbContext.FinancialCategories
                .AsNoTracking()
                .AnyAsync(item => item.Id == id, cancellationToken);
            return defaultExists
                ? FinanceOperationStatus.SystemCategoryProtected
                : FinanceOperationStatus.NotFound;
        }

        var category = await _dbContext.FinancialCategories.FirstOrDefaultAsync(
            item => item.Id == id && item.IsActive,
            cancellationToken);
        if (category is null)
        {
            return FinanceOperationStatus.NotFound;
        }

        category.Deactivate();
        await _dbContext.SaveChangesAsync(cancellationToken);
        return FinanceOperationStatus.Success;
    }

    public async Task<IReadOnlyList<FinancialEntry>> GetEntriesAsync(
        FinancialEntryKind? kind,
        FinancialEntryStatus? status,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.FinancialEntries
            .AsNoTracking()
            .Include(entry => entry.Category)
            .Include(entry => entry.Payments)
            .Include(entry => entry.Adjustments)
            .AsQueryable();
        if (kind is not null)
        {
            query = query.Where(entry => entry.Kind == kind);
        }

        if (status is FinancialEntryStatus.Pago or
            FinancialEntryStatus.Parcial or
            FinancialEntryStatus.Cancelado)
        {
            query = query.Where(entry => entry.Status == status);
        }
        else if (status is FinancialEntryStatus.Vencido or FinancialEntryStatus.Pendente)
        {
            query = query.Where(entry =>
                entry.Status == FinancialEntryStatus.Vencido ||
                entry.Status == FinancialEntryStatus.Pendente);
        }

        var entries = await query
            .OrderBy(entry => entry.DueDateUtc)
            .ThenBy(entry => entry.Description)
            .ToListAsync(cancellationToken);

        var now = UtcNow;
        foreach (var entry in entries)
        {
            entry.RecalculateStatus(now);
        }

        if (status is not null)
        {
            entries = entries
                .Where(entry => entry.Status == status.Value)
                .ToList();
        }

        return entries;
    }

    public async Task<FinancialEntry?> GetEntryAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var entry = await _dbContext.FinancialEntries
            .AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.Payments)
            .Include(item => item.Adjustments)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (entry is null)
        {
            return null;
        }

        entry.RecalculateStatus(UtcNow);
        return entry;
    }

    public async Task<FinanceOperationResult> CreatePayableAsync(
        Guid categoryId,
        string description,
        decimal amount,
        DateTime competenceDateUtc,
        DateTime dueDateUtc,
        Guid createdByUserId,
        string? supplier,
        CancellationToken cancellationToken)
    {
        var category = await _dbContext.FinancialCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item =>
                    item.Id == categoryId &&
                    item.IsActive &&
                    item.Kind == FinancialCategoryKind.Despesa,
                cancellationToken);
        if (category is null)
        {
            return new FinanceOperationResult(FinanceOperationStatus.CategoryInactive);
        }

        var entry = FinancialEntry.CreatePayable(
            categoryId,
            description,
            amount,
            competenceDateUtc,
            dueDateUtc,
            createdByUserId,
            supplier);
        entry.RecalculateStatus(UtcNow);
        await _dbContext.FinancialEntries.AddAsync(entry, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return new FinanceOperationResult(FinanceOperationStatus.Success, entry);
    }

    public async Task<FinanceOperationResult> AdjustEntryAsync(
        Guid entryId,
        Guid operationId,
        decimal amountDelta,
        string reason,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        var normalizedDelta = decimal.Round(
            amountDelta,
            2,
            MidpointRounding.AwayFromZero);
        var trimmedReason = reason.Trim();

        var replay = await _dbContext.FinancialEntryAdjustments
            .AsNoTracking()
            .FirstOrDefaultAsync(
                adjustment => adjustment.OperationId == operationId,
                cancellationToken);
        if (replay is not null)
        {
            return MatchesAdjustmentReplay(replay, entryId, normalizedDelta, trimmedReason)
                ? new FinanceOperationResult(FinanceOperationStatus.AlreadyApplied)
                : new FinanceOperationResult(FinanceOperationStatus.Conflict);
        }

        if (await _dbContext.FinancialPayments
                .AsNoTracking()
                .AnyAsync(
                    payment =>
                        payment.OperationId == operationId ||
                        payment.EstornoOperationId == operationId,
                    cancellationToken))
        {
            return new FinanceOperationResult(FinanceOperationStatus.Conflict);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        try
        {
            if (!await LockEntryAsync(entryId, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(FinanceOperationStatus.NotFound);
            }

            var entry = await _dbContext.FinancialEntries
                .Include(item => item.Category)
                .Include(item => item.Payments)
                .Include(item => item.Adjustments)
                .FirstOrDefaultAsync(item => item.Id == entryId, cancellationToken);
            if (entry is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(FinanceOperationStatus.NotFound);
            }

            replay = await _dbContext.FinancialEntryAdjustments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    adjustment => adjustment.OperationId == operationId,
                    cancellationToken);
            if (replay is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return MatchesAdjustmentReplay(replay, entryId, normalizedDelta, trimmedReason)
                    ? new FinanceOperationResult(FinanceOperationStatus.AlreadyApplied, entry)
                    : new FinanceOperationResult(FinanceOperationStatus.Conflict);
            }

            entry.AddAdjustment(normalizedDelta, trimmedReason, createdByUserId, operationId);
            entry.RecalculateStatus(UtcNow);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new FinanceOperationResult(FinanceOperationStatus.Success, entry);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or ArgumentOutOfRangeException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new FinanceOperationResult(
                exception is InvalidOperationException &&
                exception.Message.Contains("cancelado", StringComparison.OrdinalIgnoreCase)
                    ? FinanceOperationStatus.Cancelled
                    : FinanceOperationStatus.Conflict);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            var existing = await _dbContext.FinancialEntryAdjustments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    adjustment => adjustment.OperationId == operationId,
                    cancellationToken);
            return existing is not null &&
                   MatchesAdjustmentReplay(existing, entryId, normalizedDelta, trimmedReason)
                ? new FinanceOperationResult(FinanceOperationStatus.AlreadyApplied)
                : new FinanceOperationResult(FinanceOperationStatus.Conflict);
        }
    }

    public async Task<FinanceOperationResult> CancelEntryAsync(
        Guid entryId,
        string reason,
        Guid cancelledByUserId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        if (!await LockEntryAsync(entryId, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new FinanceOperationResult(FinanceOperationStatus.NotFound);
        }

        var entry = await _dbContext.FinancialEntries
            .Include(item => item.Category)
            .Include(item => item.Payments)
            .Include(item => item.Adjustments)
            .FirstOrDefaultAsync(item => item.Id == entryId, cancellationToken);
        if (entry is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new FinanceOperationResult(FinanceOperationStatus.NotFound);
        }

        if (entry.Status == FinancialEntryStatus.Cancelado)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new FinanceOperationResult(
                FinanceOperationStatus.AlreadyApplied,
                entry);
        }

        if (entry.PaidAmount > 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new FinanceOperationResult(
                FinanceOperationStatus.Conflict,
                entry);
        }

        entry.Cancel(cancelledByUserId, reason);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new FinanceOperationResult(FinanceOperationStatus.Success, entry);
    }

    public async Task<FinanceOperationResult> RegisterPaymentAsync(
        Guid entryId,
        Guid operationId,
        decimal amount,
        PaymentMethod method,
        DateTime paidAtUtc,
        Guid createdByUserId,
        string? note,
        CancellationToken cancellationToken)
    {
        var normalizedAmount = decimal.Round(
            amount,
            2,
            MidpointRounding.AwayFromZero);

        var replay = await _dbContext.FinancialPayments
            .AsNoTracking()
            .FirstOrDefaultAsync(payment => payment.OperationId == operationId, cancellationToken);
        if (replay is not null)
        {
            return MatchesPaymentReplay(replay, entryId, normalizedAmount, method)
                ? new FinanceOperationResult(
                    FinanceOperationStatus.AlreadyApplied,
                    Payment: replay)
                : new FinanceOperationResult(FinanceOperationStatus.Conflict);
        }

        if (await _dbContext.FinancialPayments
                .AsNoTracking()
                .AnyAsync(
                    payment => payment.EstornoOperationId == operationId,
                    cancellationToken) ||
            await _dbContext.FinancialEntryAdjustments
                .AsNoTracking()
                .AnyAsync(
                    adjustment => adjustment.OperationId == operationId,
                    cancellationToken))
        {
            return new FinanceOperationResult(FinanceOperationStatus.Conflict);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        try
        {
            if (!await LockEntryAsync(entryId, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(FinanceOperationStatus.NotFound);
            }

            var entry = await _dbContext.FinancialEntries
                .Include(item => item.Category)
                .Include(item => item.Payments)
                .Include(item => item.Adjustments)
                .FirstOrDefaultAsync(item => item.Id == entryId, cancellationToken);
            if (entry is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(FinanceOperationStatus.NotFound);
            }

            entry.RecalculateStatus(UtcNow);
            if (entry.Status is FinancialEntryStatus.Cancelado)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(
                    FinanceOperationStatus.Cancelled,
                    entry);
            }

            replay = await _dbContext.FinancialPayments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    payment => payment.OperationId == operationId,
                    cancellationToken);
            if (replay is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return MatchesPaymentReplay(replay, entryId, normalizedAmount, method)
                    ? new FinanceOperationResult(
                        FinanceOperationStatus.AlreadyApplied,
                        entry,
                        replay)
                    : new FinanceOperationResult(FinanceOperationStatus.Conflict);
            }

            var remaining = decimal.Round(
                entry.AdjustedAmount - entry.PaidAmount,
                2,
                MidpointRounding.AwayFromZero);
            if (normalizedAmount > remaining)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(
                    FinanceOperationStatus.Overpayment,
                    entry);
            }

            var payment = FinancialPayment.Create(
                entryId,
                operationId,
                normalizedAmount,
                method,
                paidAtUtc,
                createdByUserId,
                note);
            await _dbContext.FinancialPayments.AddAsync(payment, cancellationToken);
            entry.Payments.Add(payment);
            entry.RecalculateStatus(UtcNow);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new FinanceOperationResult(
                FinanceOperationStatus.Success,
                entry,
                payment);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            var existing = await _dbContext.FinancialPayments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    payment => payment.OperationId == operationId,
                    cancellationToken);
            return existing is not null &&
                   MatchesPaymentReplay(existing, entryId, normalizedAmount, method)
                ? new FinanceOperationResult(
                    FinanceOperationStatus.AlreadyApplied,
                    Payment: existing)
                : new FinanceOperationResult(FinanceOperationStatus.Conflict);
        }
    }

    public async Task<FinanceOperationResult> EstornarPaymentAsync(
        Guid paymentId,
        Guid operationId,
        string reason,
        Guid estornadoByUserId,
        CancellationToken cancellationToken)
    {
        var replay = await _dbContext.FinancialPayments
            .AsNoTracking()
            .FirstOrDefaultAsync(
                payment => payment.EstornoOperationId == operationId,
                cancellationToken);
        if (replay is not null)
        {
            return await BuildEstornoReplayResultAsync(replay, paymentId, cancellationToken);
        }

        if (await _dbContext.FinancialPayments
                .AsNoTracking()
                .AnyAsync(payment => payment.OperationId == operationId, cancellationToken) ||
            await _dbContext.FinancialEntryAdjustments
                .AsNoTracking()
                .AnyAsync(adjustment => adjustment.OperationId == operationId, cancellationToken))
        {
            return new FinanceOperationResult(FinanceOperationStatus.Conflict);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        try
        {
            var paymentEntryId = await _dbContext.FinancialPayments
                .AsNoTracking()
                .Where(item => item.Id == paymentId)
                .Select(item => (Guid?)item.EntryId)
                .FirstOrDefaultAsync(cancellationToken);
            if (paymentEntryId is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(FinanceOperationStatus.NotFound);
            }

            if (!await LockEntryAsync(paymentEntryId.Value, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(FinanceOperationStatus.NotFound);
            }

            var payment = await _dbContext.FinancialPayments
                .FirstOrDefaultAsync(item => item.Id == paymentId, cancellationToken);
            if (payment is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(FinanceOperationStatus.NotFound);
            }

            replay = await _dbContext.FinancialPayments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.EstornoOperationId == operationId,
                    cancellationToken);
            if (replay is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return await BuildEstornoReplayResultAsync(replay, paymentId, cancellationToken);
            }

            if (payment.Status == FinancialPaymentStatus.Estornado)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(FinanceOperationStatus.Conflict);
            }

            var entry = await _dbContext.FinancialEntries
                .Include(item => item.Category)
                .Include(item => item.Payments)
                .Include(item => item.Adjustments)
                .FirstOrDefaultAsync(item => item.Id == payment.EntryId, cancellationToken);
            if (entry is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new FinanceOperationResult(FinanceOperationStatus.NotFound);
            }

            payment.Estornar(estornadoByUserId, reason, operationId);
            entry.RecalculateStatus(UtcNow);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new FinanceOperationResult(
                FinanceOperationStatus.Success,
                entry,
                payment);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            var existing = await _dbContext.FinancialPayments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.EstornoOperationId == operationId,
                    cancellationToken);
            return existing is not null
                ? await BuildEstornoReplayResultAsync(existing, paymentId, cancellationToken)
                : new FinanceOperationResult(FinanceOperationStatus.Conflict);
        }
    }

    private async Task<FinanceOperationResult> BuildEstornoReplayResultAsync(
        FinancialPayment replay,
        Guid paymentId,
        CancellationToken cancellationToken)
    {
        if (replay.Id != paymentId)
        {
            return new FinanceOperationResult(FinanceOperationStatus.Conflict);
        }

        var entry = await GetEntryAsync(replay.EntryId, cancellationToken);
        return entry is null
            ? new FinanceOperationResult(FinanceOperationStatus.NotFound)
            : new FinanceOperationResult(
                FinanceOperationStatus.AlreadyApplied,
                entry,
                replay);
    }

    private async Task<bool> LockEntryAsync(
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var locked = await _dbContext.FinancialEntries
            .Where(item => item.Id == entryId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    item => item.Description,
                    item => item.Description),
                cancellationToken);
        return locked > 0;
    }

    private static bool MatchesAdjustmentReplay(
        FinancialEntryAdjustment existing,
        Guid entryId,
        decimal normalizedDelta,
        string trimmedReason)
    {
        return existing.EntryId == entryId &&
               existing.AmountDelta == normalizedDelta &&
               existing.Reason == trimmedReason;
    }

    private static bool MatchesPaymentReplay(
        FinancialPayment existing,
        Guid entryId,
        decimal normalizedAmount,
        PaymentMethod method)
    {
        return existing.EntryId == entryId &&
               existing.Amount == normalizedAmount &&
               existing.Method == method;
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
    }
}
