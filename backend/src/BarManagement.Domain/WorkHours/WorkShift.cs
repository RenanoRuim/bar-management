namespace BarManagement.Domain.WorkHours;

public sealed class WorkShift
{
    private WorkShift()
    {
    }

    private WorkShift(Guid employeeUserId, Guid operationId, DateTime startedAtUtc)
    {
        if (employeeUserId == Guid.Empty)
        {
            throw new ArgumentException("Funcionario obrigatorio.", nameof(employeeUserId));
        }

        if (startedAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("O instante deve estar em UTC.", nameof(startedAtUtc));
        }

        Id = Guid.NewGuid();
        OperationId = operationId;
        EmployeeUserId = employeeUserId;
        StartedAtUtc = startedAtUtc;
        Status = WorkShiftStatus.Aberto;
    }

    public Guid Id { get; private set; }

    public Guid OperationId { get; private set; }

    public Guid EmployeeUserId { get; private set; }

    public DateTime StartedAtUtc { get; private set; }

    public DateTime? EndedAtUtc { get; private set; }

    public Guid? EndOperationId { get; private set; }

    public WorkShiftStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; } = DateTime.UtcNow;

    public Guid CreatedByUserId { get; private set; }

    public ICollection<WorkInterval> Intervals { get; private set; } =
        new List<WorkInterval>();

    public ICollection<WorkShiftCorrection> Corrections { get; private set; } =
        new List<WorkShiftCorrection>();

    public static WorkShift Start(Guid employeeUserId, Guid operationId, DateTime startedAtUtc)
    {
        var shift = new WorkShift(employeeUserId, operationId, startedAtUtc)
        {
            CreatedByUserId = employeeUserId
        };
        return shift;
    }

    public void End(DateTime endedAtUtc, Guid operationId)
    {
        if (Status != WorkShiftStatus.Aberto)
        {
            throw new InvalidOperationException("Somente turno aberto pode ser encerrado.");
        }

        if (endedAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("O instante deve estar em UTC.", nameof(endedAtUtc));
        }

        if (endedAtUtc < StartedAtUtc)
        {
            throw new ArgumentException("O fim do turno nao pode ser anterior ao inicio.");
        }

        foreach (var interval in Intervals.Where(interval => interval.EndedAtUtc is null))
        {
            throw new InvalidOperationException(
                "Encerre todos os intervalos antes de finalizar o turno.");
        }

        EndedAtUtc = endedAtUtc;
        EndOperationId = operationId;
        Status = WorkShiftStatus.Fechado;
    }

    public TimeSpan NetDuration
    {
        get
        {
            if (EndedAtUtc is null)
            {
                return TimeSpan.Zero;
            }

            var gross = EndedAtUtc.Value - StartedAtUtc;
            var breaks = Intervals
                .Where(interval => interval.EndedAtUtc is not null)
                .Aggregate(
                    TimeSpan.Zero,
                    (total, interval) => total + interval.Duration);
            var net = gross - breaks;
            return net < TimeSpan.Zero ? TimeSpan.Zero : net;
        }
    }

    public void Correct(DateTime? startedAtUtc, DateTime? endedAtUtc)
    {
        if (startedAtUtc is not null)
        {
            if (startedAtUtc.Value.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException("O inicio deve estar em UTC.");
            }

            StartedAtUtc = startedAtUtc.Value;
        }

        if (endedAtUtc is not null)
        {
            if (endedAtUtc.Value.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException("O fim deve estar em UTC.");
            }

            if (endedAtUtc.Value < StartedAtUtc)
            {
                throw new ArgumentException(
                    "O fim do turno nao pode ser anterior ao inicio.");
            }

            EndedAtUtc = endedAtUtc.Value;
        }

        if (EndedAtUtc is not null)
        {
            Status = WorkShiftStatus.Corrigido;
        }
    }
}
