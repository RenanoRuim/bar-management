namespace BarManagement.Domain.WorkHours;

public sealed class WorkInterval
{
    private WorkInterval()
    {
    }

    private WorkInterval(Guid shiftId, Guid operationId, DateTime startedAtUtc)
    {
        if (shiftId == Guid.Empty)
        {
            throw new ArgumentException("Turno obrigatorio.", nameof(shiftId));
        }

        if (startedAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("O instante deve estar em UTC.", nameof(startedAtUtc));
        }

        Id = Guid.NewGuid();
        OperationId = operationId;
        ShiftId = shiftId;
        StartedAtUtc = startedAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid OperationId { get; private set; }

    public Guid ShiftId { get; private set; }

    public DateTime StartedAtUtc { get; private set; }

    public DateTime? EndedAtUtc { get; private set; }

    public Guid? EndOperationId { get; private set; }

    public static WorkInterval Start(Guid shiftId, Guid operationId, DateTime startedAtUtc)
    {
        return new WorkInterval(shiftId, operationId, startedAtUtc);
    }

    public void End(DateTime endedAtUtc, Guid operationId)
    {
        if (EndedAtUtc is not null)
        {
            throw new InvalidOperationException("O intervalo ja foi encerrado.");
        }

        if (endedAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("O instante deve estar em UTC.", nameof(endedAtUtc));
        }

        if (endedAtUtc < StartedAtUtc)
        {
            throw new ArgumentException("O fim do intervalo nao pode ser anterior ao inicio.");
        }

        EndedAtUtc = endedAtUtc;
        EndOperationId = operationId;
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
                throw new ArgumentException("O fim do intervalo nao pode ser anterior ao inicio.");
            }

            EndedAtUtc = endedAtUtc.Value;
        }
    }

    public TimeSpan Duration
    {
        get
        {
            if (EndedAtUtc is null)
            {
                return TimeSpan.Zero;
            }

            return EndedAtUtc.Value - StartedAtUtc;
        }
    }
}
