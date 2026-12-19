using BarManagement.Domain.WorkHours;

namespace BarManagement.Application.WorkHours;

public sealed class WorkHoursService : IWorkHoursService
{
    private static readonly TimeSpan MaxFutureSkew = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxPastWindow = TimeSpan.FromDays(30);

    private readonly IWorkHoursRepository _repository;

    public WorkHoursService(IWorkHoursRepository repository)
    {
        _repository = repository;
    }

    public Task<WorkShift?> GetOpenShiftAsync(
        Guid employeeUserId,
        CancellationToken cancellationToken)
    {
        return _repository.GetOpenShiftAsync(employeeUserId, cancellationToken);
    }

    public Task<WorkHoursOperationResult> StartShiftAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException("OperationId obrigatorio.");
        }

        if (startedAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("O instante deve estar em UTC.");
        }

        if (!IsWithinAllowedMarkWindow(startedAtUtc))
        {
            return Task.FromResult(
                new WorkHoursOperationResult(WorkHoursOperationStatus.InvalidTime));
        }

        return _repository.StartShiftAsync(
            employeeUserId,
            operationId,
            startedAtUtc,
            cancellationToken);
    }

    public Task<WorkHoursOperationResult> EndShiftAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime endedAtUtc,
        CancellationToken cancellationToken)
    {
        if (!IsWithinAllowedMarkWindow(endedAtUtc))
        {
            return Task.FromResult(
                new WorkHoursOperationResult(WorkHoursOperationStatus.InvalidTime));
        }

        return _repository.EndShiftAsync(
            employeeUserId,
            operationId,
            endedAtUtc,
            cancellationToken);
    }

    public Task<WorkHoursOperationResult> StartIntervalAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken)
    {
        if (!IsWithinAllowedMarkWindow(startedAtUtc))
        {
            return Task.FromResult(
                new WorkHoursOperationResult(WorkHoursOperationStatus.InvalidTime));
        }

        return _repository.StartIntervalAsync(
            employeeUserId,
            operationId,
            startedAtUtc,
            cancellationToken);
    }

    public Task<WorkHoursOperationResult> EndIntervalAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime endedAtUtc,
        CancellationToken cancellationToken)
    {
        if (!IsWithinAllowedMarkWindow(endedAtUtc))
        {
            return Task.FromResult(
                new WorkHoursOperationResult(WorkHoursOperationStatus.InvalidTime));
        }

        return _repository.EndIntervalAsync(
            employeeUserId,
            operationId,
            endedAtUtc,
            cancellationToken);
    }

    public Task<IReadOnlyList<WorkShift>> GetMyShiftsAsync(
        Guid employeeUserId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        return _repository.GetMyShiftsAsync(
            employeeUserId,
            startUtc,
            endUtc,
            cancellationToken);
    }

    public Task<IReadOnlyList<WorkShift>> GetTeamShiftsAsync(
        Guid? employeeUserId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        return _repository.GetTeamShiftsAsync(
            employeeUserId,
            startUtc,
            endUtc,
            cancellationToken);
    }

    public Task<WorkHoursOperationResult> CorrectShiftAsync(
        Guid shiftId,
        Guid? intervalId,
        DateTime? startedAtUtc,
        DateTime? endedAtUtc,
        string reason,
        Guid correctedByUserId,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var maxFuture = DateTime.UtcNow + MaxFutureSkew;
        if ((startedAtUtc.HasValue && startedAtUtc.Value > maxFuture) ||
            (endedAtUtc.HasValue && endedAtUtc.Value > maxFuture))
        {
            return Task.FromResult(
                new WorkHoursOperationResult(WorkHoursOperationStatus.InvalidTime));
        }

        return _repository.CorrectShiftAsync(
            shiftId,
            intervalId,
            startedAtUtc,
            endedAtUtc,
            reason,
            correctedByUserId,
            operationId,
            cancellationToken);
    }

    private static bool IsWithinAllowedMarkWindow(DateTime instantUtc)
    {
        var now = DateTime.UtcNow;
        return instantUtc >= now - MaxPastWindow &&
               instantUtc <= now + MaxFutureSkew;
    }
}
