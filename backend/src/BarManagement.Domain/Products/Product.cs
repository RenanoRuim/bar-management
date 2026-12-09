namespace BarManagement.Domain.Products;

public sealed class Product
{
    private Product()
    {
        Name = string.Empty;
    }

    public Product(string name, int quantity, decimal salePrice, ProductType type)
        : this(name, quantity, StockSector.Bar, salePrice, type)
    {
    }

    public Product(
        string name,
        int quantity,
        StockSector sector,
        decimal? salePrice,
        ProductType? type)
    {
        if (quantity < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(quantity),
                "A quantidade não pode ser negativa.");
        }

        if (!Enum.IsDefined(sector))
        {
            throw new ArgumentOutOfRangeException(nameof(sector), "O setor do estoque não é válido.");
        }

        if (salePrice is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(salePrice),
                "O preço de venda precisa ser maior que zero.");
        }

        if (sector == StockSector.Bar &&
            (salePrice is null || type is null || !Enum.IsDefined(type.Value)))
        {
            throw new ArgumentOutOfRangeException(
                nameof(type),
                "Produtos do Bar precisam de preço de venda e tipo válidos.");
        }

        if (sector == StockSector.Cozinha && (salePrice is not null || type is not null))
        {
            throw new ArgumentException(
                "Produtos da Cozinha não usam preço nem categoria comercial.",
                nameof(salePrice));
        }

        Id = Guid.NewGuid();
        Name = NormalizeName(name);
        Quantity = quantity;
        Sector = sector;
        SalePrice = salePrice;
        Type = type;
        IsActive = true;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public int Quantity { get; private set; }

    public decimal? SalePrice { get; private set; }

    public ProductType? Type { get; private set; }

    public bool IsActive { get; private set; }

    public StockSector Sector { get; private set; }

    public void UpdateDetails(string name, decimal? salePrice, ProductType? type)
    {
        if (salePrice is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(salePrice),
                "O preço de venda precisa ser maior que zero.");
        }

        if (Sector == StockSector.Bar &&
            (salePrice is null || type is null || !Enum.IsDefined(type.Value)))
        {
            throw new ArgumentOutOfRangeException(
                nameof(type),
                "Produtos do Bar precisam de preço de venda e tipo válidos.");
        }

        if (Sector == StockSector.Cozinha && (salePrice is not null || type is not null))
        {
            throw new ArgumentException(
                "Produtos da Cozinha não usam preço nem categoria comercial.",
                nameof(salePrice));
        }

        Name = NormalizeName(name);
        SalePrice = salePrice;
        Type = type;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    private static string NormalizeName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }
}
