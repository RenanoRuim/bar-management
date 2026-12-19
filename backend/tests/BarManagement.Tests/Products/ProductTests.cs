using BarManagement.Domain.Products;
using Xunit;

namespace BarManagement.Tests.Products;

public sealed class ProductTests
{
    [Fact]
    public void Creates_product_with_generated_id_and_trimmed_name()
    {
        var product = new Product("  Suco  ", 0, 7.50m, ProductType.Bebidas);

        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.Equal("Suco", product.Name);
        Assert.Equal(0, product.Quantity);
        Assert.Equal(7.50m, product.SalePrice);
        Assert.Equal(ProductType.Bebidas, product.Type);
        Assert.Null(product.ImageUrl);
    }

    [Fact]
    public void Rejects_negative_quantity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Product("Suco", -1, 7.50m, ProductType.Bebidas));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_zero_or_negative_sale_price(decimal salePrice)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Product("Suco", 1, salePrice, ProductType.Bebidas));
    }

    [Fact]
    public void Rejects_product_type_outside_the_defined_list()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Product("Suco", 1, 7.50m, (ProductType)99));
    }

    [Fact]
    public void Updating_details_preserves_id_and_stock_quantity()
    {
        var product = new Product("Suco", 5, 7.50m, ProductType.Bebidas);
        var id = product.Id;

        product.UpdateDetails(
            "Suco natural",
            8.00m,
            ProductType.Lanches,
            "https://cdn.example.com/suco.png");

        Assert.Equal(id, product.Id);
        Assert.Equal(5, product.Quantity);
        Assert.Equal("Suco natural", product.Name);
        Assert.Equal(8.00m, product.SalePrice);
        Assert.Equal(ProductType.Lanches, product.Type);
        Assert.Equal("https://cdn.example.com/suco.png", product.ImageUrl);
    }

    [Fact]
    public void Deactivating_product_does_not_remove_it_or_change_its_stock()
    {
        var product = new Product("Suco", 5, 7.50m, ProductType.Bebidas);

        product.Deactivate();

        Assert.False(product.IsActive);
        Assert.Equal(5, product.Quantity);
    }

    [Fact]
    public void Kitchen_products_do_not_require_commercial_price_or_category()
    {
        var product = new Product("  Arroz  ", 8, StockSector.Cozinha, null, null);

        Assert.Equal("Arroz", product.Name);
        Assert.Equal(StockSector.Cozinha, product.Sector);
        Assert.Null(product.SalePrice);
        Assert.Null(product.Type);
    }

    [Theory]
    [InlineData("https://images.example.com/coca-cola.webp")]
    [InlineData("http://192.168.1.10:5080/uploads/products/abc123.jpg")]
    [InlineData("/uploads/products/a1b2c3d4.png")]
    public void Accepts_safe_product_image_urls(string imageUrl)
    {
        var product = new Product("Coca-Cola", 12, 6.50m, ProductType.Bebidas, imageUrl);
        Assert.Equal(imageUrl, product.ImageUrl);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("/uploads/products/../../appsettings.json")]
    [InlineData("ftp://example.com/coca.png")]
    public void Rejects_unsafe_product_image_urls(string unsafeUrl)
    {
        Assert.Throws<ArgumentException>(
            () => new Product("Coca-Cola", 12, 6.50m, ProductType.Bebidas, unsafeUrl));
    }
}
