namespace BarManagement.Domain.Orders;

public sealed class MenuDish
{
    private MenuDish()
    {
        Name = string.Empty;
    }

    private MenuDish(string name, decimal salePrice, Guid createdByUserId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (salePrice <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(salePrice), "O preço deve ser maior que zero.");
        }

        if (createdByUserId == Guid.Empty)
        {
            throw new ArgumentException("O usuário autenticado é obrigatório.", nameof(createdByUserId));
        }

        Id = Guid.NewGuid();
        Name = name.Trim();
        SalePrice = salePrice;
        IsActive = true;
        CreatedAtUtc = DateTime.UtcNow;
        CreatedByUserId = createdByUserId;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public decimal SalePrice { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    public static MenuDish Create(string name, decimal salePrice, Guid createdByUserId)
    {
        return new MenuDish(name, salePrice, createdByUserId);
    }

    public void Update(string name, decimal salePrice, Guid updatedByUserId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (salePrice <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(salePrice), "O preço deve ser maior que zero.");
        }

        if (updatedByUserId == Guid.Empty)
        {
            throw new ArgumentException("O usuário autenticado é obrigatório.", nameof(updatedByUserId));
        }

        Name = name.Trim();
        SalePrice = salePrice;
        UpdatedAtUtc = DateTime.UtcNow;
        UpdatedByUserId = updatedByUserId;
    }

    public void Deactivate()
    {
        IsActive = false;
    }
}
