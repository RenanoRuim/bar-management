namespace BarManagement.Domain.Orders;

public sealed class DailyMenu
{
    private DailyMenu()
    {
    }

    private DailyMenu(
        DateOnly menuDate,
        Guid createdByUserId)
    {
        if (createdByUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "O usuario autenticado e obrigatorio.",
                nameof(createdByUserId));
        }

        Id = Guid.NewGuid();
        MenuDate = menuDate;
        Status = DailyMenuStatus.Rascunho;
        CreatedAtUtc = DateTime.UtcNow;
        CreatedByUserId = createdByUserId;
    }

    public Guid Id { get; private set; }

    public DateOnly MenuDate { get; private set; }

    public DailyMenuStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTime? PublishedAtUtc { get; private set; }

    public Guid? PublishedByUserId { get; private set; }

    public ICollection<DailyMenuItem> Items { get; private set; } =
        new List<DailyMenuItem>();

    public static DailyMenu Create(DateOnly menuDate, Guid createdByUserId)
    {
        return new DailyMenu(menuDate, createdByUserId);
    }

    public void Publish(Guid publishedByUserId)
    {
        if (Status == DailyMenuStatus.Publicado)
        {
            throw new InvalidOperationException(
                "O cardapio ja esta publicado.");
        }

        if (publishedByUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "O usuario autenticado e obrigatorio.",
                nameof(publishedByUserId));
        }

        Status = DailyMenuStatus.Publicado;
        PublishedAtUtc = DateTime.UtcNow;
        PublishedByUserId = publishedByUserId;
    }

    public void ReopenDraft()
    {
        throw new InvalidOperationException(
            "Um cardapio publicado nao pode voltar a rascunho.");
    }
}
