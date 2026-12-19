using BarManagement.Application.WorkHours;
using BarManagement.Domain.WorkHours;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BarManagement.Infrastructure.Persistence;

public sealed class WorkHoursRepository : IWorkHoursRepository
{
    private readonly BarManagementDbContext _dbContext;

    public WorkHoursRepository(BarManagementDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<WorkShift?> GetOpenShiftAsync(
        Guid employeeUserId,
        CancellationToken cancellationToken)
    {
        return _dbContext.WorkShifts
            .Include(shift => shift.Intervals)
            .Include(shift => shift.Corrections)
            .FirstOrDefaultAsync(
                shift =>
                    shift.EmployeeUserId == employeeUserId &&
                    shift.Status == WorkShiftStatus.Aberto,
                cancellationToken);
    }

    public async Task<WorkHoursOperationResult> StartShiftAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken)
    {
        var replay = await _dbContext.WorkShifts
            .AsNoTracking()
            .Include(shift => shift.Intervals)
            .Include(shift => shift.Corrections)
            .FirstOrDefaultAsync(
                shift => shift.OperationId == operationId,
                cancellationToken);
        if (replay is not null)
        {
            return replay.EmployeeUserId == employeeUserId &&
                   replay.StartedAtUtc == startedAtUtc
                ? new WorkHoursOperationResult(
                    WorkHoursOperationStatus.AlreadyApplied,
                    replay)
                : new WorkHoursOperationResult(
                    WorkHoursOperationStatus.Conflict);
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var open = await _dbContext.WorkShifts
                .AnyAsync(
                    shift =>
                        shift.EmployeeUserId == employeeUserId &&
                        shift.Status == WorkShiftStatus.Aberto,
                    cancellationToken);
            if (open)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new WorkHoursOperationResult(
                    WorkHoursOperationStatus.ShiftOpen);
            }

            var shift = WorkShift.Start(
                employeeUserId,
                operationId,
                startedAtUtc);
            await _dbContext.WorkShifts.AddAsync(shift, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.Success,
                shift);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            var existing = await _dbContext.WorkShifts
                .AsNoTracking()
                .Include(item => item.Intervals)
                .Include(item => item.Corrections)
                .FirstOrDefaultAsync(
                    item => item.OperationId == operationId,
                    cancellationToken);
            return existing is not null &&
                   existing.EmployeeUserId == employeeUserId &&
                   existing.StartedAtUtc == startedAtUtc
                ? new WorkHoursOperationResult(
                    WorkHoursOperationStatus.AlreadyApplied,
                    existing)
                : new WorkHoursOperationResult(
                    WorkHoursOperationStatus.Conflict);
        }
    }

    public async Task<WorkHoursOperationResult> EndShiftAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime endedAtUtc,
        CancellationToken cancellationToken)
    {
        var existingByEndOp = await _dbContext.WorkShifts
            .AsNoTracking()
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item => item.EndOperationId == operationId,
                cancellationToken);
        if (existingByEndOp is not null)
        {
            return existingByEndOp.EmployeeUserId == employeeUserId
                ? new WorkHoursOperationResult(
                    WorkHoursOperationStatus.AlreadyApplied,
                    existingByEndOp)
                : new WorkHoursOperationResult(
                    WorkHoursOperationStatus.Conflict);
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var replayInTx = await _dbContext.WorkShifts
            .AsNoTracking()
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item => item.EndOperationId == operationId,
                cancellationToken);
        if (replayInTx is not null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return replayInTx.EmployeeUserId == employeeUserId
                ? new WorkHoursOperationResult(
                    WorkHoursOperationStatus.AlreadyApplied,
                    replayInTx)
                : new WorkHoursOperationResult(
                    WorkHoursOperationStatus.Conflict);
        }

        var shift = await _dbContext.WorkShifts
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item =>
                    item.EmployeeUserId == employeeUserId &&
                    item.Status == WorkShiftStatus.Aberto,
                cancellationToken);
        if (shift is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.NoOpenShift);
        }

        try
        {
            shift.End(endedAtUtc, operationId);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.Success,
                shift);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or ArgumentException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WorkHoursOperationResult(
                exception is InvalidOperationException &&
                exception.Message.Contains("intervalos")
                    ? WorkHoursOperationStatus.IntervalOpen
                    : WorkHoursOperationStatus.InvalidTime);
        }
    }

    public async Task<WorkHoursOperationResult> StartIntervalAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken)
    {
        var existingShift = await _dbContext.WorkShifts
            .AsNoTracking()
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item => item.Intervals.Any(interval => interval.OperationId == operationId),
                cancellationToken);
        if (existingShift is not null)
        {
            return existingShift.EmployeeUserId == employeeUserId
                ? new WorkHoursOperationResult(
                    WorkHoursOperationStatus.AlreadyApplied,
                    existingShift)
                : new WorkHoursOperationResult(
                    WorkHoursOperationStatus.Conflict);
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var replayInTx = await _dbContext.WorkShifts
            .AsNoTracking()
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item => item.Intervals.Any(interval => interval.OperationId == operationId),
                cancellationToken);
        if (replayInTx is not null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return replayInTx.EmployeeUserId == employeeUserId
                ? new WorkHoursOperationResult(
                    WorkHoursOperationStatus.AlreadyApplied,
                    replayInTx)
                : new WorkHoursOperationResult(
                    WorkHoursOperationStatus.Conflict);
        }

        var shift = await _dbContext.WorkShifts
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item =>
                    item.EmployeeUserId == employeeUserId &&
                    item.Status == WorkShiftStatus.Aberto,
                cancellationToken);
        if (shift is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.NoOpenShift);
        }

        if (shift.Intervals.Any(interval => interval.EndedAtUtc is null))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.IntervalOpen);
        }

        if (startedAtUtc < shift.StartedAtUtc)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.InvalidTime);
        }

        var interval = WorkInterval.Start(
            shift.Id,
            operationId,
            startedAtUtc);
        await _dbContext.WorkIntervals.AddAsync(interval, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new WorkHoursOperationResult(
            WorkHoursOperationStatus.Success,
            shift);
    }

    public async Task<WorkHoursOperationResult> EndIntervalAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime endedAtUtc,
        CancellationToken cancellationToken)
    {
        var existingShift = await _dbContext.WorkShifts
            .AsNoTracking()
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item => item.Intervals.Any(interval => interval.EndOperationId == operationId),
                cancellationToken);
        if (existingShift is not null)
        {
            return existingShift.EmployeeUserId == employeeUserId
                ? new WorkHoursOperationResult(
                    WorkHoursOperationStatus.AlreadyApplied,
                    existingShift)
                : new WorkHoursOperationResult(
                    WorkHoursOperationStatus.Conflict);
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var replayInTx = await _dbContext.WorkShifts
            .AsNoTracking()
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item => item.Intervals.Any(interval => interval.EndOperationId == operationId),
                cancellationToken);
        if (replayInTx is not null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return replayInTx.EmployeeUserId == employeeUserId
                ? new WorkHoursOperationResult(
                    WorkHoursOperationStatus.AlreadyApplied,
                    replayInTx)
                : new WorkHoursOperationResult(
                    WorkHoursOperationStatus.Conflict);
        }

        var shift = await _dbContext.WorkShifts
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item =>
                    item.EmployeeUserId == employeeUserId &&
                    item.Status == WorkShiftStatus.Aberto,
                cancellationToken);
        if (shift is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.NoOpenShift);
        }

        var interval = shift.Intervals.FirstOrDefault(
            item => item.EndedAtUtc is null);
        if (interval is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.NoOpenShift);
        }

        try
        {
            interval.End(endedAtUtc, operationId);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.Success,
                shift);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or ArgumentException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.InvalidTime);
        }
    }

    public async Task<IReadOnlyList<WorkShift>> GetMyShiftsAsync(
        Guid employeeUserId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        return await GetShiftsAsync(
            employeeUserId,
            startUtc,
            endUtc,
            cancellationToken);
    }

    public async Task<IReadOnlyList<WorkShift>> GetTeamShiftsAsync(
        Guid? employeeUserId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        return await GetShiftsAsync(
            employeeUserId,
            startUtc,
            endUtc,
            cancellationToken);
    }

    private async Task<IReadOnlyList<WorkShift>> GetShiftsAsync(
        Guid? employeeUserId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.WorkShifts
            .AsNoTracking()
            .Include(shift => shift.Intervals)
            .Include(shift => shift.Corrections)
            .Where(shift =>
                shift.StartedAtUtc >= startUtc &&
                shift.StartedAtUtc < endUtc);
        if (employeeUserId is not null)
        {
            query = query.Where(
                shift => shift.EmployeeUserId == employeeUserId);
        }

        return await query
            .OrderByDescending(shift => shift.StartedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<WorkHoursOperationResult> CorrectShiftAsync(
        Guid shiftId,
        Guid? intervalId,
        DateTime? startedAtUtc,
        DateTime? endedAtUtc,
        string reason,
        Guid correctedByUserId,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        var replay = await _dbContext.WorkShiftCorrections
            .AsNoTracking()
            .FirstOrDefaultAsync(
                correction => correction.OperationId == operationId,
                cancellationToken);
        if (replay is not null)
        {
            return await BuildCorrectionReplayResultAsync(
                replay,
                shiftId,
                intervalId,
                cancellationToken);
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var replayInTx = await _dbContext.WorkShiftCorrections
            .AsNoTracking()
            .FirstOrDefaultAsync(
                correction => correction.OperationId == operationId,
                cancellationToken);
        if (replayInTx is not null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return await BuildCorrectionReplayResultAsync(
                replayInTx,
                shiftId,
                intervalId,
                cancellationToken);
        }

        var shift = await _dbContext.WorkShifts
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(
                item => item.Id == shiftId,
                cancellationToken);
        if (shift is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.NotFound);
        }

        try
        {
            if (intervalId is not null)
            {
                var interval = shift.Intervals.FirstOrDefault(
                    item => item.Id == intervalId);
                if (interval is null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new WorkHoursOperationResult(
                        WorkHoursOperationStatus.NotFound);
                }

                var previousStarted = interval.StartedAtUtc;
                var previousEnded = interval.EndedAtUtc;
                interval.Correct(startedAtUtc, endedAtUtc);
                await _dbContext.WorkShiftCorrections.AddAsync(
                    WorkShiftCorrection.Create(
                        shift.Id,
                        interval.Id,
                        "Interval",
                        previousStarted.ToString("O") +
                            (previousEnded is null
                                ? string.Empty
                                : "|" + previousEnded.Value.ToString("O")),
                        (startedAtUtc ?? interval.StartedAtUtc).ToString("O") +
                            "|" +
                            (endedAtUtc ?? interval.EndedAtUtc)?.ToString("O"),
                        correctedByUserId,
                        reason,
                        operationId),
                    cancellationToken);
            }
            else
            {
                var previousStarted = shift.StartedAtUtc;
                var previousEnded = shift.EndedAtUtc;
                if (startedAtUtc is not null)
                {
                    shift.Correct(startedAtUtc, endedAtUtc);
                }
                else
                {
                    shift.Correct(null, endedAtUtc);
                }

                await _dbContext.WorkShiftCorrections.AddAsync(
                    WorkShiftCorrection.Create(
                        shift.Id,
                        null,
                        "Shift",
                        previousStarted.ToString("O") +
                            (previousEnded is null
                                ? string.Empty
                                : "|" + previousEnded.Value.ToString("O")),
                        (startedAtUtc ?? shift.StartedAtUtc).ToString("O") +
                            "|" +
                            (endedAtUtc ?? shift.EndedAtUtc)?.ToString("O"),
                        correctedByUserId,
                        reason,
                        operationId),
                    cancellationToken);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.Success,
                shift);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            var existing = await _dbContext.WorkShiftCorrections
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    correction => correction.OperationId == operationId,
                    cancellationToken);
            return existing is not null
                ? await BuildCorrectionReplayResultAsync(
                    existing,
                    shiftId,
                    intervalId,
                    cancellationToken)
                : new WorkHoursOperationResult(WorkHoursOperationStatus.Conflict);
        }
    }

    private async Task<WorkHoursOperationResult> BuildCorrectionReplayResultAsync(
        WorkShiftCorrection replay,
        Guid shiftId,
        Guid? intervalId,
        CancellationToken cancellationToken)
    {
        if (replay.ShiftId != shiftId || replay.IntervalId != intervalId)
        {
            return new WorkHoursOperationResult(
                WorkHoursOperationStatus.Conflict);
        }

        var shift = await _dbContext.WorkShifts
            .AsNoTracking()
            .Include(item => item.Intervals)
            .Include(item => item.Corrections)
            .FirstOrDefaultAsync(item => item.Id == shiftId, cancellationToken);
        return shift is null
            ? new WorkHoursOperationResult(WorkHoursOperationStatus.NotFound)
            : new WorkHoursOperationResult(
                WorkHoursOperationStatus.AlreadyApplied,
                shift);
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
    }
}
