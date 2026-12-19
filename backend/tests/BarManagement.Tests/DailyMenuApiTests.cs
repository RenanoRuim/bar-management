using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Domain.Orders;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BarManagement.Tests;

public sealed class DailyMenuApiTests : IAsyncLifetime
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
    public async Task Only_admin_can_save_copy_publish_and_employee_can_toggle_availability()
    {
        await CreateUserAsync("menu-admin@example.com", RoleNames.Admin);
        await CreateUserAsync("menu-employee@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("menu-admin@example.com");
        var employeeToken = await LoginAsync("menu-employee@example.com");

        SetBearer(employeeToken);
        using var deniedSave = await _client.PutAsJsonAsync(
            "/api/daily-menus/2026-12-09",
            new
            {
                menuDate = "2026-12-09",
                items = Array.Empty<object>()
            });
        Assert.Equal(HttpStatusCode.Forbidden, deniedSave.StatusCode);

        using var deniedPublish = await _client.PostAsync(
            "/api/daily-menus/2026-12-09/publish",
            content: null);
        Assert.Equal(HttpStatusCode.Forbidden, deniedPublish.StatusCode);

        SetBearer(adminToken);
        using var dishResponse = await _client.PostAsJsonAsync(
            "/api/menu/dishes",
            new { name = "Prato do dia", salePrice = 22.50m });
        Assert.Equal(HttpStatusCode.Created, dishResponse.StatusCode);
        var dish = await dishResponse.Content.ReadFromJsonAsync<MenuDishResponse>(JsonOptions);
        Assert.NotNull(dish);

        using var saveResponse = await _client.PutAsJsonAsync(
            "/api/daily-menus/2026-12-09",
            new
            {
                menuDate = "2026-12-09",
                items = new[]
                {
                    new
                    {
                        dishId = dish.Id,
                        displayOrder = 1,
                        isAvailable = true,
                        price = 20.00m
                    }
                }
            });
        Assert.Equal(HttpStatusCode.OK, saveResponse.StatusCode);
        var draft = await saveResponse.Content.ReadFromJsonAsync<DailyMenuResponse>(JsonOptions);
        Assert.NotNull(draft);
        Assert.Equal(DailyMenuStatus.Rascunho, draft.Status);

        SetBearer(employeeToken);
        using var toggleResponse = await _client.PutAsJsonAsync(
            "/api/daily-menus/2026-12-09/items/" + dish.Id + "/availability",
            new { isAvailable = false });
        Assert.Equal(HttpStatusCode.OK, toggleResponse.StatusCode);

        SetBearer(adminToken);
        using var copyResponse = await _client.PostAsJsonAsync(
            "/api/daily-menus/copy",
            new
            {
                sourceDate = "2026-12-09",
                targetDate = "2026-12-10"
            });
        Assert.Equal(HttpStatusCode.OK, copyResponse.StatusCode);

        using var publishResponse = await _client.PostAsync(
            "/api/daily-menus/2026-12-09/publish",
            content: null);
        Assert.Equal(HttpStatusCode.OK, publishResponse.StatusCode);
        var published = await publishResponse.Content.ReadFromJsonAsync<DailyMenuResponse>(JsonOptions);
        Assert.NotNull(published);
        Assert.Equal(DailyMenuStatus.Publicado, published.Status);

        using var editPublished = await _client.PutAsJsonAsync(
            "/api/daily-menus/2026-12-09",
            new
            {
                menuDate = "2026-12-09",
                items = new[]
                {
                    new
                    {
                        dishId = dish.Id,
                        displayOrder = 2,
                        isAvailable = true,
                        price = 23.00m
                    }
                }
            });
        Assert.Equal(HttpStatusCode.Conflict, editPublished.StatusCode);
    }

    [Fact]
    public async Task Published_menu_blocks_unavailable_dish_and_preserves_snapshot_price()
    {
        await CreateUserAsync("menu-order-admin@example.com", RoleNames.Admin);
        await CreateUserAsync("menu-order-employee@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("menu-order-admin@example.com");
        var employeeToken = await LoginAsync("menu-order-employee@example.com");

        SetBearer(adminToken);
        using var dishResponse = await _client.PostAsJsonAsync(
            "/api/menu/dishes",
            new { name = "Feijoada", salePrice = 30m });
        var dish = await dishResponse.Content.ReadFromJsonAsync<MenuDishResponse>(JsonOptions);
        Assert.NotNull(dish);

        using var tableResponse = await _client.PostAsJsonAsync(
            "/api/tables",
            new { name = "Mesa Cardapio" });
        var table = await tableResponse.Content.ReadFromJsonAsync<RestaurantTableResponse>(JsonOptions);
        Assert.NotNull(table);

        var today = GetSaoPauloDate();
        using var saveResponse = await _client.PutAsJsonAsync(
            $"/api/daily-menus/{today:yyyy-MM-dd}",
            new
            {
                menuDate = today.ToString("yyyy-MM-dd"),
                items = new[]
                {
                    new
                    {
                        dishId = dish.Id,
                        displayOrder = 1,
                        isAvailable = false,
                        price = 28m
                    }
                }
            });
        Assert.Equal(HttpStatusCode.OK, saveResponse.StatusCode);

        using var publishResponse = await _client.PostAsync(
            $"/api/daily-menus/{today:yyyy-MM-dd}/publish",
            content: null);
        Assert.Equal(HttpStatusCode.OK, publishResponse.StatusCode);

        SetBearer(employeeToken);
        using var orderResponse = await _client.PostAsync(
            $"/api/tables/{table.Id}/orders",
            content: null);
        var order = await orderResponse.Content.ReadFromJsonAsync<DiningOrderResponse>(JsonOptions);
        Assert.NotNull(order);

        using var blockedResponse = await _client.PostAsJsonAsync(
            $"/api/orders/{order.Id}/items",
            new
            {
                operationId = Guid.NewGuid(),
                menuDishId = dish.Id,
                quantity = 1
            });
        Assert.Equal(HttpStatusCode.Conflict, blockedResponse.StatusCode);

        SetBearer(adminToken);
        using var availableResponse = await _client.PutAsJsonAsync(
            $"/api/daily-menus/{today:yyyy-MM-dd}/items/{dish.Id}/availability",
            new { isAvailable = true });
        Assert.Equal(HttpStatusCode.OK, availableResponse.StatusCode);

        using var catalogPriceResponse = await _client.PutAsJsonAsync(
            $"/api/menu/dishes/{dish.Id}",
            new { name = "Feijoada especial", salePrice = 35m });
        Assert.Equal(HttpStatusCode.OK, catalogPriceResponse.StatusCode);

        SetBearer(employeeToken);
        using var allowedResponse = await _client.PostAsJsonAsync(
            $"/api/orders/{order.Id}/items",
            new
            {
                operationId = Guid.NewGuid(),
                menuDishId = dish.Id,
                quantity = 1
            });
        Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
        var orderAfterItem = await allowedResponse.Content.ReadFromJsonAsync<OrderItemAddResponse>(JsonOptions);
        Assert.NotNull(orderAfterItem);
        var item = Assert.Single(orderAfterItem.Order.Items);
        Assert.Equal("Feijoada", item.Name);
        Assert.Equal(28m, item.UnitPrice);
    }

    [Fact]
    public async Task Copying_daily_menu_ignores_dishes_deactivated_in_catalog()
    {
        await CreateUserAsync("menu-copy-admin@example.com", RoleNames.Admin);
        var adminToken = await LoginAsync("menu-copy-admin@example.com");
        SetBearer(adminToken);

        using var activeDishResp = await _client.PostAsJsonAsync(
            "/api/menu/dishes",
            new { name = "Prato Ativo", salePrice = 25m });
        var activeDish = await activeDishResp.Content.ReadFromJsonAsync<MenuDishResponse>(JsonOptions);
        Assert.NotNull(activeDish);

        using var retiredDishResp = await _client.PostAsJsonAsync(
            "/api/menu/dishes",
            new { name = "Prato Descontinuado", salePrice = 19m });
        var retiredDish = await retiredDishResp.Content.ReadFromJsonAsync<MenuDishResponse>(JsonOptions);
        Assert.NotNull(retiredDish);

        using var saveResp = await _client.PutAsJsonAsync(
            "/api/daily-menus/2026-11-01",
            new
            {
                menuDate = "2026-11-01",
                items = new[]
                {
                    new { dishId = activeDish.Id, displayOrder = 1, isAvailable = true, price = 25m },
                    new { dishId = retiredDish.Id, displayOrder = 2, isAvailable = true, price = 19m }
                }
            });
        Assert.Equal(HttpStatusCode.OK, saveResp.StatusCode);

        using var deactivateResp = await _client.DeleteAsync($"/api/menu/dishes/{retiredDish.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deactivateResp.StatusCode);

        using var copyResp = await _client.PostAsJsonAsync(
            "/api/daily-menus/copy",
            new { sourceDate = "2026-11-01", targetDate = "2026-11-02" });
        Assert.Equal(HttpStatusCode.OK, copyResp.StatusCode);
        var copied = await copyResp.Content.ReadFromJsonAsync<DailyMenuResponse>(JsonOptions);
        Assert.NotNull(copied);
        var remainingItem = Assert.Single(copied.Items);
        Assert.Equal(activeDish.Id, remainingItem.DishId);
    }

    private static DateOnly GetSaoPauloDate()
    {
        TimeZoneInfo timezone;
        try
        {
            timezone = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        }
        catch (TimeZoneNotFoundException)
        {
            timezone = TimeZoneInfo.FindSystemTimeZoneById(
                "E. South America Standard Time");
        }

        return DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timezone));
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
        await userManager.AddToRoleAsync(user, role);
        return user.Id;
    }

    private async Task<string> LoginAsync(string email)
    {
        using var response = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = TestPassword });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        return login.AccessToken;
    }

    private void SetBearer(string token)
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    private static JsonSerializerOptions JsonOptions { get; } =
        new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

    private sealed record OrderItemAddResponse(
        bool AlreadyApplied,
        DiningOrderResponse Order);

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
