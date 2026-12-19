using BarManagement.Domain.WorkHours;

namespace BarManagement.Application.WorkHours;

public enum WorkHoursOperationStatus
{
    Success,
    AlreadyApplied,
    NotFound,
    Conflict,
    ShiftOpen,
    IntervalOpen,
    NoOpenShift,
    InvalidTime
}

public sealed record WorkHoursOperationResult(
    WorkHoursOperationStatus Status,
    WorkShift? Shift = null);

public sealed record WorkHoursTotals(
    DateOnly Date,
    TimeSpan Gross,
    TimeSpan Break,
    TimeSpan Net);

public sealed record WorkHoursSummary(
    IReadOnlyList<WorkShift> Shifts,
    WorkHoursTotals? Day,
    WorkHoursTotals? Week,
    WorkHoursTotals? Month);
