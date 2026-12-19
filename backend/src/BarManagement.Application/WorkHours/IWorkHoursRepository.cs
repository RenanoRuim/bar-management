using BarManagement.Domain.WorkHours;

namespace BarManagement.Application.WorkHours;

public interface IWorkHoursRepository
{
    Task<WorkShift?> GetOpenShiftAsync(
        Guid employeeUserId,
        CancellationToken cancellationToken);

    Task<WorkHoursOperationResult> StartShiftAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken);

    Task<WorkHoursOperationResult> EndShiftAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime endedAtUtc,
        CancellationToken cancellationToken);

    Task<WorkHoursOperationResult> StartIntervalAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime startedAtUtc,
        CancellationToken cancellationToken);

    Task<WorkHoursOperationResult> EndIntervalAsync(
        Guid employeeUserId,
        Guid operationId,
        DateTime endedAtUtc,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkShift>> GetMyShiftsAsync(
        Guid employeeUserId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkShift>> GetTeamShiftsAsync(
        Guid? employeeUserId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken);

    Task<WorkHoursOperationResult> CorrectShiftAsync(
        Guid shiftId,
        Guid? intervalId,
        DateTime? startedAtUtc,
        DateTime? endedAtUtc,
        string reason,
        Guid correctedByUserId,
        Guid operationId,
        CancellationToken cancellationToken);
}
