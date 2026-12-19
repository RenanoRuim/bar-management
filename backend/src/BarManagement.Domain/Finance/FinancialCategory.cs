namespace BarManagement.Domain.Finance;

public sealed class FinancialCategory
{
    public static readonly Guid DefaultSalesRevenueCategoryId =
        new("10000000-0000-0000-0000-000000000001");

    private FinancialCategory()
    {
        Name = string.Empty;
    }

    private FinancialCategory(string name, FinancialCategoryKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), "Tipo de categoria invalido.");
        }

        Id = Guid.NewGuid();
        Name = name.Trim();
        Kind = kind;
        IsActive = true;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public FinancialCategoryKind Kind { get; private set; }

    public bool IsActive { get; private set; }

    public static FinancialCategory Create(string name, FinancialCategoryKind kind)
    {
        return new FinancialCategory(name, kind);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }

    public void Deactivate()
    {
        IsActive = false;
    }
}
