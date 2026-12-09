using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Domain.Orders;
using BarManagement.Domain.Products;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BarManagement.Tests;

public sealed class OrdersApiTests : IAsyncLifetime
{
    private const string TestPassword = "GoodTest1!";
    private readonly AuthApiFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        await _factory.InitializeDatabaseAsync();
    }

    [Fact]
    public async Task Employee_and_admin_can_order_close_and_admin_can_return_sale_for_correction()
    {
        var adminId = await CreateUserAsync("orders-admin@example.com", RoleNames.Admin);
        var employeeId = await CreateUserAsync("orders-employee@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("orders-admin@example.com");
        var employeeToken = await LoginAsync("orders-employee@example.com");

        SetBearer(adminToken);
        using var tableResponse = await _client.PostAsJsonAsync(
            "/api/tables",
            new { name = "Mesa 1" });
        Assert.Equal(HttpStatusCode.Created, tableResponse.StatusCode);
        var table = await tableResponse.Content.ReadFromJsonAsync<RestaurantTableResponse>(JsonOptions);
        Assert.NotNull(table);

        using var dishResponse = await _client.PostAsJsonAsync(
            "/api/menu/dishes",
            new { name = "Prato do dia", salePrice = 19.50m });
        Assert.Equal(HttpStatusCode.Created, dishResponse.StatusCode);
        var dish = await dishResponse.Content.ReadFromJsonAsync<MenuDishResponse>(JsonOptions);
        Assert.NotNull(dish);

        using var barProductResponse = await _client.PostAsJsonAsync(
            "/api/stock/Bar/products",
            new { name = "Suco", quantity = 1, salePrice = 7.50m, type = "Bebidas" });
        Assert.Equal(HttpStatusCode.Created, barProductResponse.StatusCode);
        var barProduct = await barProductResponse.Content.ReadFromJsonAsync<ProductResponse>(JsonOptions);
        Assert.NotNull(barProduct);

        using var kitchenProductResponse = await _client.PostAsJsonAsync(
            "/api/stock/Cozinha/products",
            new { name = "Farinha", quantity = 5 });
        Assert.Equal(HttpStatusCode.Created, kitchenProductResponse.StatusCode);
        var kitchenProduct = await kitchenProductResponse.Content.ReadFromJsonAsync<ProductResponse>(JsonOptions);
        Assert.NotNull(kitchenProduct);
        using var zeroStockResponse = await _client.PostAsJsonAsync(
            "/api/stock/Bar/products",
            new { name = "Água", quantity = 0, salePrice = 2.50m, type = "Bebidas" });
        Assert.Equal(HttpStatusCode.Created, zeroStockResponse.StatusCode);
        var zeroStockProduct = await zeroStockResponse.Content.ReadFromJsonAsync<ProductResponse>(JsonOptions);
        Assert.NotNull(zeroStockProduct);

        SetBearer(employeeToken);
        using var createOrderResponse = await _client.PostAsync(
            $"/api/tables/{table.Id}/orders",
            content: null);
        Assert.Equal(HttpStatusCode.Created, createOrderResponse.StatusCode);
        var createdOrder = await createOrderResponse.Content.ReadFromJsonAsync<DiningOrderResponse>(JsonOptions);
        Assert.NotNull(createdOrder);

        var barOperationId = Guid.NewGuid();
        var addBarItem = new
        {
            operationId = barOperationId,
            productId = barProduct.Id,
            quantity = 1
        };
        using var firstAdd = await _client.PostAsJsonAsync(
            $"/api/orders/{createdOrder.Id}/items",
            addBarItem);
        Assert.Equal(HttpStatusCode.OK, firstAdd.StatusCode);
        using var replayedAdd = await _client.PostAsJsonAsync(
            $"/api/orders/{createdOrder.Id}/items",
            addBarItem);
        Assert.Equal(HttpStatusCode.OK, replayedAdd.StatusCode);
        var replay = await replayedAdd.Content.ReadFromJsonAsync<OrderItemAddResponse>(JsonOptions);
        Assert.NotNull(replay);
        Assert.True(replay.AlreadyApplied);

        using var insufficient = await _client.PostAsJsonAsync(
            $"/api/orders/{createdOrder.Id}/items",
            new { operationId = Guid.NewGuid(), productId = zeroStockProduct.Id, quantity = 1 });
        Assert.Equal(HttpStatusCode.Conflict, insufficient.StatusCode);
        Assert.Equal(0, await CountWithdrawalsAsync(zeroStockProduct.Id));

        using var addDish = await _client.PostAsJsonAsync(
            $"/api/orders/{createdOrder.Id}/items",
            new { operationId = Guid.NewGuid(), menuDishId = dish.Id, quantity = 1 });
        Assert.Equal(HttpStatusCode.OK, addDish.StatusCode);

        using (var noEmployeeReview = await _client.GetAsync("/api/sales/pending"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, noEmployeeReview.StatusCode);
        }

        SetBearer(adminToken);
        using var changeBarPrice = await _client.PutAsJsonAsync(
            $"/api/stock/Bar/products/{barProduct.Id}",
            new { name = "Suco atualizado", salePrice = 9.00m, type = "Bebidas" });
        Assert.Equal(HttpStatusCode.OK, changeBarPrice.StatusCode);
        using var changeDishPrice = await _client.PutAsJsonAsync(
            $"/api/menu/dishes/{dish.Id}",
            new { name = "Prato atualizado", salePrice = 25.00m });
        Assert.Equal(HttpStatusCode.OK, changeDishPrice.StatusCode);

        using var orderAfterPriceChange = await _client.GetAsync($"/api/orders/{createdOrder.Id}");
        var order = await orderAfterPriceChange.Content.ReadFromJsonAsync<DiningOrderResponse>(JsonOptions);
        Assert.NotNull(order);
        Assert.Equal(7.50m, Assert.Single(order.Items, item => item.ProductId == barProduct.Id).UnitPrice);
        Assert.Equal(19.50m, Assert.Single(order.Items, item => item.MenuDishId == dish.Id).UnitPrice);
        Assert.DoesNotContain(order.Items, item => item.ProductId == zeroStockProduct.Id);
        Assert.Equal(5, await ReadProductQuantityAsync(kitchenProduct.Id));
        Assert.Equal(0, await ReadProductQuantityAsync(barProduct.Id));
        Assert.All(order.Items, item => Assert.Equal(employeeId, item.CreatedByUserId));
        Assert.Equal(employeeId, (await FindStockMovementAsync(barOperationId)).CreatedByUserId);

        SetBearer(employeeToken);
        using var closeResponse = await _client.PostAsync(
            $"/api/orders/{createdOrder.Id}/close",
            content: null);
        Assert.Equal(HttpStatusCode.OK, closeResponse.StatusCode);
        var sale = await closeResponse.Content.ReadFromJsonAsync<SaleResponse>(JsonOptions);
        Assert.NotNull(sale);
        Assert.Equal(SaleStatus.Pendente, sale.Status);
        Assert.Equal(employeeId, sale.ClosedByUserId);
        Assert.Equal(27.00m, sale.Total);

        using var deniedValidation = await _client.PostAsJsonAsync(
            $"/api/sales/{sale.Id}/validate",
            new { reason = "Conferido" });
        Assert.Equal(HttpStatusCode.Forbidden, deniedValidation.StatusCode);

        SetBearer(adminToken);
        using var returnResponse = await _client.PostAsJsonAsync(
            $"/api/sales/{sale.Id}/return",
            new { reason = "Corrigir quantidade" });
        Assert.Equal(HttpStatusCode.OK, returnResponse.StatusCode);
        var returnedSale = await returnResponse.Content.ReadFromJsonAsync<SaleResponse>(JsonOptions);
        Assert.NotNull(returnedSale);
        Assert.Equal(SaleStatus.Devolvida, returnedSale.Status);
        Assert.Equal(adminId, returnedSale.ReviewedByUserId);

        using var reopenedOrderResponse = await _client.GetAsync($"/api/orders/{createdOrder.Id}");
        var reopenedOrder = await reopenedOrderResponse.Content.ReadFromJsonAsync<DiningOrderResponse>(JsonOptions);
        Assert.NotNull(reopenedOrder);
        Assert.Equal(DiningOrderStatus.Aberto, reopenedOrder.Status);
        Assert.Equal(createdOrder.Id, reopenedOrder.Id);
        Assert.Equal(2, reopenedOrder.Items.Count);

        SetBearer(employeeToken);
        var reductionOperationId = Guid.NewGuid();
        var barItem = Assert.Single(reopenedOrder.Items, item => item.ProductId == barProduct.Id);
        using var reduction = await _client.PostAsJsonAsync(
            $"/api/orders/{createdOrder.Id}/items/{barItem.Id}/reductions",
            new
            {
                operationId = reductionOperationId,
                quantity = 1,
                reason = "Correção do pedido"
            });
        Assert.Equal(HttpStatusCode.OK, reduction.StatusCode);
        using var reductionReplay = await _client.PostAsJsonAsync(
            $"/api/orders/{createdOrder.Id}/items/{barItem.Id}/reductions",
            new
            {
                operationId = reductionOperationId,
                quantity = 1,
                reason = "Correção do pedido"
            });
        Assert.Equal(HttpStatusCode.OK, reductionReplay.StatusCode);
        var correctedOrder = await reductionReplay.Content.ReadFromJsonAsync<OrderItemAddResponse>(JsonOptions);
        Assert.NotNull(correctedOrder);
        Assert.True(correctedOrder.AlreadyApplied);
        Assert.Equal(0, await ReadProductQuantityAsync(barProduct.Id));
        var adjustedItem = Assert.Single(correctedOrder.Order.Items, item => item.Id == barItem.Id);
        Assert.Equal(0, adjustedItem.QuantityRemaining);
        Assert.Equal(employeeId, Assert.Single(adjustedItem.Adjustments).CreatedByUserId);

        SetBearer(adminToken);
        using var explicitStockCompensation = await _client.PostAsJsonAsync(
            $"/api/stock/Bar/products/{barProduct.Id}/adjustments",
            new
            {
                operationId = Guid.NewGuid(),
                compensatesMovementId = barItem.StockMovementId,
                delta = 1,
                justification = "Reposição aprovada pelo Admin após correção do pedido"
            });
        Assert.Equal(HttpStatusCode.OK, explicitStockCompensation.StatusCode);
        Assert.Equal(1, await ReadProductQuantityAsync(barProduct.Id));

        using var adminOrderResponse = await _client.PostAsync(
            $"/api/tables/{table.Id}/orders",
            content: null);
        Assert.Equal(HttpStatusCode.Created, adminOrderResponse.StatusCode);
        var adminOrder = await adminOrderResponse.Content.ReadFromJsonAsync<DiningOrderResponse>(JsonOptions);
        Assert.NotNull(adminOrder);
        using var adminDishAdd = await _client.PostAsJsonAsync(
            $"/api/orders/{adminOrder.Id}/items",
            new { operationId = Guid.NewGuid(), menuDishId = dish.Id, quantity = 1 });
        Assert.Equal(HttpStatusCode.OK, adminDishAdd.StatusCode);
        using var adminClose = await _client.PostAsync(
            $"/api/orders/{adminOrder.Id}/close",
            content: null);
        Assert.Equal(HttpStatusCode.OK, adminClose.StatusCode);
        var adminSale = await adminClose.Content.ReadFromJsonAsync<SaleResponse>(JsonOptions);
        Assert.NotNull(adminSale);
        Assert.Equal(adminId, adminSale.ClosedByUserId);
        using var adminValidation = await _client.PostAsJsonAsync(
            $"/api/sales/{adminSale.Id}/validate",
            new { reason = "Conferido pelo Admin" });
        Assert.Equal(HttpStatusCode.OK, adminValidation.StatusCode);
    }

    [Fact]
    public async Task Order_routes_require_authentication_and_only_admin_can_manage_tables()
    {
        var employeeId = await CreateUserAsync("orders-roles@example.com", RoleNames.Employee);
        var employeeToken = await LoginAsync("orders-roles@example.com");

        using var anonymousTables = await _client.GetAsync("/api/tables");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousTables.StatusCode);

        SetBearer(employeeToken);
        using var deniedTable = await _client.PostAsJsonAsync("/api/tables", new { name = "Mesa 2" });
        Assert.Equal(HttpStatusCode.Forbidden, deniedTable.StatusCode);
        using var employeeTables = await _client.GetAsync("/api/tables");
        Assert.Equal(HttpStatusCode.OK, employeeTables.StatusCode);

        Assert.NotEqual(Guid.Empty, employeeId);
    }

    [Fact]
    public async Task Concurrent_order_additions_of_last_unit_create_one_item_and_movement()
    {
        await CreateUserAsync("orders-race-admin@example.com", RoleNames.Admin);
        var employeeId = await CreateUserAsync("orders-race-employee@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("orders-race-admin@example.com");
        var employeeToken = await LoginAsync("orders-race-employee@example.com");

        SetBearer(adminToken);
        using var tableResponse = await _client.PostAsJsonAsync(
            "/api/tables",
            new { name = "Mesa concorrente" });
        var table = await tableResponse.Content.ReadFromJsonAsync<RestaurantTableResponse>(JsonOptions);
        Assert.NotNull(table);
        using var productResponse = await _client.PostAsJsonAsync(
            "/api/stock/Bar/products",
            new { name = "Última lata", quantity = 1, salePrice = 4m, type = "Bebidas" });
        var product = await productResponse.Content.ReadFromJsonAsync<ProductResponse>(JsonOptions);
        Assert.NotNull(product);

        SetBearer(employeeToken);
        using var orderResponse = await _client.PostAsync(
            $"/api/tables/{table.Id}/orders",
            content: null);
        var order = await orderResponse.Content.ReadFromJsonAsync<DiningOrderResponse>(JsonOptions);
        Assert.NotNull(order);

        var attempts = new[]
        {
            _client.PostAsJsonAsync(
                $"/api/orders/{order.Id}/items",
                new { operationId = Guid.NewGuid(), productId = product.Id, quantity = 1 }),
            _client.PostAsJsonAsync(
                $"/api/orders/{order.Id}/items",
                new { operationId = Guid.NewGuid(), productId = product.Id, quantity = 1 })
        };
        var responses = await Task.WhenAll(attempts);
        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        using var orderAfterRaceResponse = await _client.GetAsync($"/api/orders/{order.Id}");
        var orderAfterRace = await orderAfterRaceResponse.Content.ReadFromJsonAsync<DiningOrderResponse>(JsonOptions);
        Assert.NotNull(orderAfterRace);
        Assert.Single(orderAfterRace.Items);
        Assert.Equal(employeeId, orderAfterRace.Items[0].CreatedByUserId);
        Assert.Equal(0, await ReadProductQuantityAsync(product.Id));
        Assert.Equal(1, await CountWithdrawalsAsync(product.Id));
    }

    private async Task<Guid> CreateUserAsync(string email, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roleManager.RoleExistsAsync(role))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>(role));
            Assert.True(roleResult.Succeeded);
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Email = email, UserName = email };
        var createResult = await userManager.CreateAsync(user, TestPassword);
        Assert.True(createResult.Succeeded);
        var addRoleResult = await userManager.AddToRoleAsync(user, role);
        Assert.True(addRoleResult.Succeeded);
        return user.Id;
    }

    private async Task<string> LoginAsync(string email)
    {
        using var response = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = TestPassword });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        Assert.NotNull(login);
        return login.AccessToken;
    }

    private async Task<int> ReadProductQuantityAsync(Guid productId)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
        var product = await dbContext.Products.FindAsync(productId);
        Assert.NotNull(product);
        return product.Quantity;
    }

    private async Task<StockMovement> FindStockMovementAsync(Guid operationId)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
        var movement = await dbContext.StockMovements.SingleAsync(
            item => item.OperationId == operationId);
        return movement;
    }

    private async Task<int> CountWithdrawalsAsync(Guid productId)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
        return await dbContext.StockMovements.CountAsync(
            movement => movement.ProductId == productId &&
                        movement.Type == StockMovementType.Retirada);
    }

    private void SetBearer(string token)
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static JsonSerializerOptions JsonOptions { get; } =
        new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private sealed record OrderItemAddResponse(bool AlreadyApplied, DiningOrderResponse Order);
}
