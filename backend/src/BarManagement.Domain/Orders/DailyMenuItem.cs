namespace BarManagement.Domain.Orders;

public sealed class DailyMenuItem
{
    private DailyMenuItem()
    {
        DishName = string.Empty;
    }

    private DailyMenuItem(
        Guid dailyMenuId,
        Guid dishId,
        string dishName,
        decimal price,
        int displayOrder,
        bool isAvailable)
    {
        if (dailyMenuId == Guid.Empty || dishId == Guid.Empty)
        {
            throw new ArgumentException(
                "Cardapio e prato sao obrigatorios.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(dishName);
        if (price <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(price),
                "O preco deve ser maior que zero.");
        }

        if (displayOrder < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(displayOrder),
                "A ordem nao pode ser negativa.");
        }

        Id = Guid.NewGuid();
        DailyMenuId = dailyMenuId;
        DishId = dishId;
        DishName = dishName.Trim();
        Price = decimal.Round(price, 2, MidpointRounding.AwayFromZero);
        DisplayOrder = displayOrder;
        IsAvailable = isAvailable;
    }

    public Guid Id { get; private set; }

    public Guid DailyMenuId { get; private set; }

    public Guid DishId { get; private set; }

    public string DishName { get; private set; } = string.Empty;

    public decimal Price { get; private set; }

    public int DisplayOrder { get; private set; }

    public bool IsAvailable { get; private set; }

    public static DailyMenuItem Create(
        Guid dailyMenuId,
        Guid dishId,
        string dishName,
        decimal price,
        int displayOrder,
        bool isAvailable)
    {
        return new DailyMenuItem(
            dailyMenuId,
            dishId,
            dishName,
            price,
            displayOrder,
            isAvailable);
    }

    public void UpdateDraft(
        decimal price,
        int displayOrder,
        bool isAvailable)
    {
        if (price <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(price),
                "O preco deve ser maior que zero.");
        }

        if (displayOrder < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(displayOrder),
                "A ordem nao pode ser negativa.");
        }

        Price = decimal.Round(price, 2, MidpointRounding.AwayFromZero);
        DisplayOrder = displayOrder;
        IsAvailable = isAvailable;
    }

    public void SetAvailability(bool isAvailable)
    {
        IsAvailable = isAvailable;
    }
}
