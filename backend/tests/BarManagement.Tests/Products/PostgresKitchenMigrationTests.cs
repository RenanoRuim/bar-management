using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Domain.Products;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace BarManagement.Tests.Products;

public sealed class PostgresKitchenMigrationTests
{
    private const string TestPassword = "GoodTest1!";

    private static JsonSerializerOptions JsonOptions { get; } =
        new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

    [Fact]
    public void Migrations_generate_PostgreSQL_DDL_dropping_not_null_on_products_sale_price()
    {
        var options = new DbContextOptionsBuilder<BarManagementDbContext>()
            .UseNpgsql("Host=localhost;Database=ddl_verification;Username=postgres;Password=postgres")
            .Options;

        using var dbContext = new BarManagementDbContext(options);
        var migrator = dbContext.GetService<IMigrator>();
        var fullSql = migrator.GenerateScript();

        Assert.Contains(
            "ALTER TABLE products ALTER COLUMN sale_price DROP NOT NULL;",
            fullSql);
        Assert.Contains(
            "ck_products_commercial_fields_by_sector",
            fullSql);
    }

    [Fact]
    public async Task Kitchen_product_lifecycle_and_constraints_succeed_on_migrated_PostgreSQL()
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets<Program>(optional: true)
            .AddEnvironmentVariables()
            .Build();
        var configuredConnectionString = config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            return;
        }

        var adminBuilder = new NpgsqlConnectionStringBuilder(configuredConnectionString)
        {
            Database = "postgres",
            Timeout = 5
        };

        await using var adminConnection = new NpgsqlConnection(adminBuilder.ConnectionString);
        try
        {
            await adminConnection.OpenAsync();
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            return;
        }

        var tempDatabaseName = $"bar_mgmt_p0_verify_{Guid.NewGuid():N}";
        await using (var createDbCmd = new NpgsqlCommand(
                         $"CREATE DATABASE \"{tempDatabaseName}\";",
                         adminConnection))
        {
            await createDbCmd.ExecuteNonQueryAsync();
        }

        var tempBuilder = new NpgsqlConnectionStringBuilder(configuredConnectionString)
        {
            Database = tempDatabaseName,
            Pooling = false
        };

        try
        {
            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.ConfigureAppConfiguration((_, appConfig) =>
                    {
                        appConfig.AddInMemoryCollection(new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:DefaultConnection"] = tempBuilder.ConnectionString,
                            ["Authentication:Jwt:SigningKey"] = AuthApiFactory.SigningKey
                        });
                    });
                });

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
                await db.Database.MigrateAsync();

                await using var checkConnection = new NpgsqlConnection(tempBuilder.ConnectionString);
                await checkConnection.OpenAsync();

                // 1. Verify products.sale_price is nullable in information_schema
                await using (var nullableCmd = new NpgsqlCommand(
                                 """
                                 SELECT is_nullable
                                 FROM information_schema.columns
                                 WHERE table_schema = 'public'
                                   AND table_name = 'products'
                                   AND column_name = 'sale_price';
                                 """,
                                 checkConnection))
                {
                    var isNullable = (string?)await nullableCmd.ExecuteScalarAsync();
                    Assert.Equal("YES", isNullable);
                }

                // 2. Verify DB check constraint rejects invalid Bar/Cozinha combinations
                var invalidBarException = await Assert.ThrowsAsync<PostgresException>(async () =>
                {
                    await using var invalidBarCmd = new NpgsqlCommand(
                        """
                        INSERT INTO products (id, name, quantity, sale_price, type, sector, is_active)
                        VALUES (@id, 'Bar invalido', 1, NULL, 'Bebidas', 'Bar', TRUE);
                        """,
                        checkConnection);
                    invalidBarCmd.Parameters.AddWithValue("id", Guid.NewGuid());
                    await invalidBarCmd.ExecuteNonQueryAsync();
                });
                Assert.Equal(PostgresErrorCodes.CheckViolation, invalidBarException.SqlState);

                var invalidBarNoTypeException = await Assert.ThrowsAsync<PostgresException>(async () =>
                {
                    await using var invalidBarCmd = new NpgsqlCommand(
                        """
                        INSERT INTO products (id, name, quantity, sale_price, type, sector, is_active)
                        VALUES (@id, 'Bar sem tipo', 1, 10.00, NULL, 'Bar', TRUE);
                        """,
                        checkConnection);
                    invalidBarCmd.Parameters.AddWithValue("id", Guid.NewGuid());
                    await invalidBarCmd.ExecuteNonQueryAsync();
                });
                Assert.Equal(PostgresErrorCodes.CheckViolation, invalidBarNoTypeException.SqlState);

                var invalidKitchenException = await Assert.ThrowsAsync<PostgresException>(async () =>
                {
                    await using var invalidKitchenCmd = new NpgsqlCommand(
                        """
                        INSERT INTO products (id, name, quantity, sale_price, type, sector, is_active)
                        VALUES (@id, 'Cozinha invalida', 1, 10.00, NULL, 'Cozinha', TRUE);
                        """,
                        checkConnection);
                    invalidKitchenCmd.Parameters.AddWithValue("id", Guid.NewGuid());
                    await invalidKitchenCmd.ExecuteNonQueryAsync();
                });
                Assert.Equal(PostgresErrorCodes.CheckViolation, invalidKitchenException.SqlState);

                // Seed Admin user
                var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                if (!await roleManager.RoleExistsAsync(RoleNames.Admin))
                {
                    await roleManager.CreateAsync(new IdentityRole<Guid>(RoleNames.Admin));
                }

                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var admin = new ApplicationUser
                {
                    Email = "pg-admin@example.com",
                    UserName = "pg-admin@example.com"
                };
                var createAdmin = await userManager.CreateAsync(admin, TestPassword);
                Assert.True(createAdmin.Succeeded);
                await userManager.AddToRoleAsync(admin, RoleNames.Admin);
            }

            using var client = factory.CreateClient();
            using var loginResp = await client.PostAsJsonAsync(
                "/api/auth/login",
                new { email = "pg-admin@example.com", password = TestPassword });
            Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
            var login = await loginResp.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
            Assert.NotNull(login);
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", login.AccessToken);

            // 3. POST /api/stock/Cozinha/products with only name and quantity -> 201 Created
            using var createKitchenResp = await client.PostAsJsonAsync(
                "/api/stock/Cozinha/products",
                new { name = "Insumo sonda", quantity = 2 });
            Assert.Equal(HttpStatusCode.Created, createKitchenResp.StatusCode);
            var kitchenProduct = await createKitchenResp.Content.ReadFromJsonAsync<ProductResponse>(JsonOptions);
            Assert.NotNull(kitchenProduct);
            Assert.Equal(StockSector.Cozinha, kitchenProduct.Sector);
            Assert.Null(kitchenProduct.SalePrice);
            Assert.Null(kitchenProduct.Type);
            Assert.Equal(2, kitchenProduct.Quantity);

            // 4. GET /api/stock/Cozinha/products returns the created product
            using var listKitchenResp = await client.GetAsync("/api/stock/Cozinha/products");
            Assert.Equal(HttpStatusCode.OK, listKitchenResp.StatusCode);
            var kitchenProducts = await listKitchenResp.Content.ReadFromJsonAsync<List<ProductResponse>>(JsonOptions);
            Assert.NotNull(kitchenProducts);
            Assert.Contains(kitchenProducts, item => item.Id == kitchenProduct.Id && item.Name == "Insumo sonda");

            // 5. Entry, withdrawal, and movement history succeed for the Kitchen product
            using var entryResp = await client.PostAsJsonAsync(
                $"/api/stock/Cozinha/products/{kitchenProduct.Id}/entries",
                new { operationId = Guid.NewGuid(), quantity = 3 });
            Assert.Equal(HttpStatusCode.OK, entryResp.StatusCode);

            using var withdrawalResp = await client.PostAsJsonAsync(
                $"/api/stock/Cozinha/products/{kitchenProduct.Id}/withdrawals",
                new { operationId = Guid.NewGuid(), quantity = 1, reason = "ConsumoInterno" });
            Assert.Equal(HttpStatusCode.OK, withdrawalResp.StatusCode);

            using var movementsResp = await client.GetAsync(
                $"/api/stock/Cozinha/products/{kitchenProduct.Id}/movements");
            Assert.Equal(HttpStatusCode.OK, movementsResp.StatusCode);
            var movements = await movementsResp.Content.ReadFromJsonAsync<List<StockMovementResponse>>(JsonOptions);
            Assert.NotNull(movements);
            Assert.Equal(3, movements.Count);

            // 6. Bar without price returns 400; Cozinha with price or type returns 400
            using (var barWithoutPrice = await client.PostAsJsonAsync(
                       "/api/stock/Bar/products",
                       new { name = "Refrigerante sem preco", quantity = 2, type = "Bebidas" }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, barWithoutPrice.StatusCode);
            }

            using (var kitchenWithPrice = await client.PostAsJsonAsync(
                       "/api/stock/Cozinha/products",
                       new { name = "Insumo com preco", quantity = 2, salePrice = 12.5m }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, kitchenWithPrice.StatusCode);
            }

            using (var kitchenWithType = await client.PostAsJsonAsync(
                       "/api/stock/Cozinha/products",
                       new { name = "Insumo com tipo", quantity = 2, type = "Lanches" }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, kitchenWithType.StatusCode);
            }

            // 7. Bar with valid price and type still returns 201
            using (var validBarResp = await client.PostAsJsonAsync(
                       "/api/stock/Bar/products",
                       new { name = "Suco natural", quantity = 4, salePrice = 9.5m, type = "Bebidas" }))
            {
                Assert.Equal(HttpStatusCode.Created, validBarResp.StatusCode);
            }
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var dropCmd = new NpgsqlCommand(
                $"DROP DATABASE IF EXISTS \"{tempDatabaseName}\" WITH (FORCE);",
                adminConnection);
            await dropCmd.ExecuteNonQueryAsync();
        }
    }
}
