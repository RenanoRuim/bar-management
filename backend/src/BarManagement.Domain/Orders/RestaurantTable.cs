namespace BarManagement.Domain.Orders;

public sealed class RestaurantTable
{
    private RestaurantTable()
    {
        Name = string.Empty;
    }

    private RestaurantTable(string name, Guid createdByUserId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("O usuário autenticado é obrigatório.", nameof(createdByUserId));
        }

        Id = Guid.NewGuid();
        Name = name.Trim();
        IsActive = true;
        CreatedAtUtc = DateTime.UtcNow;
        CreatedByUserId = createdByUserId;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public ICollection<DiningOrder> Orders { get; private set; } = new List<DiningOrder>();

    public static RestaurantTable Create(string name, Guid createdByUserId)
    {
        return new RestaurantTable(name, createdByUserId);
    }

    public void Deactivate()
    {
        IsActive = false;
    }
}
