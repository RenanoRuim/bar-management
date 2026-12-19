using System.Text.RegularExpressions;

namespace BarManagement.Domain.Products;

public sealed partial class Product
{
    public const int MaxImageUrlLength = 500;

    private Product()
    {
        Name = string.Empty;
    }

    public Product(
        string name,
        int quantity,
        decimal salePrice,
        ProductType type,
        string? imageUrl = null)
        : this(name, quantity, StockSector.Bar, salePrice, type, imageUrl)
    {
    }

    public Product(
        string name,
        int quantity,
        StockSector sector,
        decimal? salePrice,
        ProductType? type,
        string? imageUrl = null)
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
        ImageUrl = NormalizeImageUrl(imageUrl);
        IsActive = true;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public int Quantity { get; private set; }

    public decimal? SalePrice { get; private set; }

    public ProductType? Type { get; private set; }

    public string? ImageUrl { get; private set; }

    public bool IsActive { get; private set; }

    public StockSector Sector { get; private set; }

    public void UpdateDetails(
        string name,
        decimal? salePrice,
        ProductType? type,
        string? imageUrl = null)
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
        ImageUrl = NormalizeImageUrl(imageUrl);
    }

    public void SetImageUrl(string? imageUrl)
    {
        ImageUrl = NormalizeImageUrl(imageUrl);
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public static bool IsValidImageUrl(string? raw, out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var trimmed = raw.Trim();
        if (trimmed.Length > MaxImageUrlLength)
        {
            errorMessage = $"A URL da imagem deve ter no máximo {MaxImageUrlLength} caracteres.";
            return false;
        }

        if (SafeLocalUploadPathRegex().IsMatch(trimmed))
        {
            return true;
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
            !string.IsNullOrWhiteSpace(uri.Host))
        {
            return true;
        }

        errorMessage = "Informe uma URL http(s) válida ou um caminho de imagem enviado ao servidor.";
        return false;
    }

    private static string? NormalizeImageUrl(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return null;
        }

        if (!IsValidImageUrl(imageUrl, out var errorMessage))
        {
            throw new ArgumentException(errorMessage, nameof(imageUrl));
        }

        return imageUrl.Trim();
    }

    private static string NormalizeName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name.Trim();
    }

    [GeneratedRegex(@"^/uploads/products/[a-zA-Z0-9_-]+\.(jpg|jpeg|png|webp)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SafeLocalUploadPathRegex();
}
