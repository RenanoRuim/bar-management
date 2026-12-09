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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BarManagement.Tests;

public sealed class AuthApiTests : IAsyncLifetime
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
    public async Task Login_valid_and_invalid_credentials_and_identity_endpoint()
    {
        var adminId = await CreateUserAsync("admin-login@example.com", RoleNames.Admin);

        using var validResponse = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "admin-login@example.com", password = TestPassword });
        Assert.Equal(HttpStatusCode.OK, validResponse.StatusCode);
        var login = await validResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        Assert.Equal(adminId, login.User.Id);
        Assert.Contains(RoleNames.Admin, login.User.Roles);
        Assert.True(login.ExpiresAtUtc > DateTime.UtcNow);

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.AccessToken);
        using var identityResponse = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, identityResponse.StatusCode);
        var identity = await identityResponse.Content.ReadFromJsonAsync<AuthenticatedUserResponse>();
        Assert.NotNull(identity);
        Assert.Equal(adminId, identity.Id);

        using var invalidResponse = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "admin-login@example.com", password = "WrongPassword1!" });
        Assert.Equal(HttpStatusCode.Unauthorized, invalidResponse.StatusCode);
    }

    [Fact]
    public async Task Protected_routes_enforce_roles_and_accounts_are_employee_only()
    {
        var adminId = await CreateUserAsync("admin-access@example.com", RoleNames.Admin);
        var employeeId = await CreateUserAsync("employee-access@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("admin-access@example.com");
        var employeeToken = await LoginAsync("employee-access@example.com");

        using (var anonymousProducts = await _client.GetAsync("/api/products"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, anonymousProducts.StatusCode);
        }

        SetBearer(employeeToken);
        using (var employeeProducts = await _client.GetAsync("/api/products"))
        {
            Assert.Equal(HttpStatusCode.OK, employeeProducts.StatusCode);
        }

        using (var deniedCreate = await _client.PostAsJsonAsync(
                   "/api/products",
                   new { name = "Suco", quantity = 2, salePrice = 4.5, type = "Bebidas" }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedCreate.StatusCode);
        }

        using (var deniedEntry = await _client.PostAsJsonAsync(
                   $"/api/products/{Guid.NewGuid()}/entries",
                   new { operationId = Guid.NewGuid(), quantity = 1 }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedEntry.StatusCode);
        }

        using (var deniedAccount = await _client.PostAsJsonAsync(
                   "/api/accounts/employees",
                   new { email = "denied@example.com", password = TestPassword }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedAccount.StatusCode);
        }

        _client.DefaultRequestHeaders.Authorization = null;
        using (var anonymousAccount = await _client.PostAsJsonAsync(
                   "/api/accounts/employees",
                   new { email = "anonymous@example.com", password = TestPassword }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, anonymousAccount.StatusCode);
        }

        SetBearer(adminToken);
        using (var adminProducts = await _client.GetAsync("/api/products"))
        {
            Assert.Equal(HttpStatusCode.OK, adminProducts.StatusCode);
        }

        using var createEmployee = await _client.PostAsJsonAsync(
            "/api/accounts/employees",
            new
            {
                email = "created-employee@example.com",
                password = TestPassword,
                roles = new[] { RoleNames.Admin }
            });
        Assert.Equal(HttpStatusCode.Created, createEmployee.StatusCode);
        var created = await createEmployee.Content.ReadFromJsonAsync<AuthenticatedUserResponse>();
        Assert.NotNull(created);
        Assert.Single(created.Roles);
        Assert.Equal(RoleNames.Employee, created.Roles[0]);

        using var adminCreateProduct = await _client.PostAsJsonAsync(
            "/api/products",
            new { name = "Soda", quantity = 2, salePrice = 5.0, type = "Bebidas" });
        Assert.Equal(HttpStatusCode.Created, adminCreateProduct.StatusCode);
        var product = await adminCreateProduct.Content.ReadFromJsonAsync<ProductResponse>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter() }
            });
        Assert.NotNull(product);
        var productId = product.Id;

        SetBearer(employeeToken);
        using (var deniedUpdate = await _client.PutAsJsonAsync(
                   $"/api/products/{productId}",
                   new { name = "Renamed", salePrice = 5.0, type = "Bebidas" }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedUpdate.StatusCode);
        }

        using (var deniedDeactivate = await _client.DeleteAsync($"/api/products/{productId}"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedDeactivate.StatusCode);
        }

        using var employeeWithdrawal = await _client.PostAsJsonAsync(
            $"/api/products/{productId}/withdrawals",
            new
            {
                operationId = Guid.NewGuid(),
                quantity = 1,
                reason = "Perda",
                userId = adminId
            });
        Assert.Equal(HttpStatusCode.OK, employeeWithdrawal.StatusCode);

        SetBearer(adminToken);
        using var adminEntry = await _client.PostAsJsonAsync(
            $"/api/products/{productId}/entries",
            new { operationId = Guid.NewGuid(), quantity = 1 });
        Assert.Equal(HttpStatusCode.OK, adminEntry.StatusCode);

        using var adminWithdrawal = await _client.PostAsJsonAsync(
            $"/api/products/{productId}/withdrawals",
            new { operationId = Guid.NewGuid(), quantity = 1, reason = "Venda" });
        Assert.Equal(HttpStatusCode.OK, adminWithdrawal.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
            var openingMovement = await dbContext.StockMovements
                .SingleAsync(movement =>
                    movement.ProductId == productId &&
                    movement.Type == StockMovementType.SaldoInicial);
            Assert.Equal(adminId, openingMovement.CreatedByUserId);
        }
    }

    [Fact]
    public async Task New_movements_record_authenticated_user_and_keep_older_null_author_records()
    {
        var employeeId = await CreateUserAsync("employee-author@example.com", RoleNames.Employee);
        var employeeToken = await LoginAsync("employee-author@example.com");
        Guid productId;
        var initialMovement = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
            var product = new Product("Água", 5, 2.0m, ProductType.Bebidas);
            productId = product.Id;
            dbContext.Products.Add(product);
            dbContext.StockMovements.Add(StockMovement.CreateInitial(productId, 5));
            await dbContext.SaveChangesAsync();
            initialMovement = (await dbContext.StockMovements
                .SingleAsync(movement => movement.ProductId == productId)).Id;
        }

        SetBearer(employeeToken);
        var spoofedUserId = Guid.NewGuid();
        using var withdrawal = await _client.PostAsJsonAsync(
            $"/api/products/{productId}/withdrawals",
            new
            {
                operationId = Guid.NewGuid(),
                quantity = 2,
                reason = "Perda",
                userId = spoofedUserId
            });
        Assert.Equal(HttpStatusCode.OK, withdrawal.StatusCode);

        using var historyResponse = await _client.GetAsync($"/api/products/{productId}/movements");
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        var history = await historyResponse.Content.ReadFromJsonAsync<List<StockMovementResponse>>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter() }
            });
        Assert.NotNull(history);
        Assert.Contains(history, movement =>
            movement.Id == initialMovement && movement.CreatedByUserId is null);
        Assert.Contains(history, movement =>
            movement.Type == StockMovementType.Retirada &&
            movement.CreatedByUserId == employeeId &&
            movement.CreatedByUserId != spoofedUserId);
    }

    [Fact]
    public async Task Stock_sectors_are_isolated_and_internal_consumption_is_reviewed_and_compensated()
    {
        await CreateUserAsync("admin-sectors@example.com", RoleNames.Admin);
        var employeeId = await CreateUserAsync("employee-sectors@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("admin-sectors@example.com");
        var employeeToken = await LoginAsync("employee-sectors@example.com");

        SetBearer(adminToken);
        using var createKitchenProduct = await _client.PostAsJsonAsync(
            "/api/stock/Cozinha/products",
            new { name = "Arroz", quantity = 2 });
        Assert.Equal(HttpStatusCode.Created, createKitchenProduct.StatusCode);
        var kitchenProduct = await createKitchenProduct.Content
            .ReadFromJsonAsync<ProductResponse>(JsonOptions);
        Assert.NotNull(kitchenProduct);
        Assert.Equal(StockSector.Cozinha, kitchenProduct.Sector);
        Assert.Null(kitchenProduct.SalePrice);
        Assert.Null(kitchenProduct.Type);

        using var createBarProduct = await _client.PostAsJsonAsync(
            "/api/stock/Bar/products",
            new { name = "Suco", quantity = 2, salePrice = 4.5, type = "Bebidas" });
        Assert.Equal(HttpStatusCode.Created, createBarProduct.StatusCode);
        var barProduct = await createBarProduct.Content
            .ReadFromJsonAsync<ProductResponse>(JsonOptions);
        Assert.NotNull(barProduct);

        SetBearer(employeeToken);
        using (var kitchenList = await _client.GetAsync("/api/stock/Cozinha/products"))
        {
            Assert.Equal(HttpStatusCode.OK, kitchenList.StatusCode);
            var products = await kitchenList.Content.ReadFromJsonAsync<List<ProductResponse>>(JsonOptions);
            Assert.NotNull(products);
            Assert.Contains(products, product => product.Id == kitchenProduct.Id);
            Assert.DoesNotContain(products, product => product.Id == barProduct.Id);
        }

        using (var deniedKitchenCreate = await _client.PostAsJsonAsync(
                   "/api/stock/Cozinha/products",
                   new { name = "Feijão", quantity = 1 }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedKitchenCreate.StatusCode);
        }

        using (var crossSectorHistory = await _client.GetAsync(
                   $"/api/stock/Bar/products/{kitchenProduct.Id}/movements"))
        {
            Assert.Equal(HttpStatusCode.NotFound, crossSectorHistory.StatusCode);
        }

        using (var deniedReviewList = await _client.GetAsync(
                   "/api/stock/Cozinha/internal-consumption/reviews"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedReviewList.StatusCode);
        }

        var operationId = Guid.NewGuid();
        var withdrawalPayload = new
        {
            operationId,
            quantity = 1,
            reason = "ConsumoInterno"
        };
        using var withdrawal = await _client.PostAsJsonAsync(
            $"/api/stock/Cozinha/products/{kitchenProduct.Id}/withdrawals",
            withdrawalPayload);
        Assert.Equal(HttpStatusCode.OK, withdrawal.StatusCode);
        var withdrawalResult = await withdrawal.Content.ReadFromJsonAsync<StockChangeResponse>(
            JsonOptions);
        Assert.NotNull(withdrawalResult);
        Assert.Equal(StockExitReason.ConsumoInterno, withdrawalResult.ExitReason);

        using var replayedWithdrawal = await _client.PostAsJsonAsync(
            $"/api/stock/Cozinha/products/{kitchenProduct.Id}/withdrawals",
            withdrawalPayload);
        Assert.Equal(HttpStatusCode.OK, replayedWithdrawal.StatusCode);
        var replay = await replayedWithdrawal.Content.ReadFromJsonAsync<StockChangeResponse>(
            JsonOptions);
        Assert.NotNull(replay);
        Assert.True(replay.Replayed);

        using var employeeReview = await _client.PostAsJsonAsync(
            $"/api/stock/Cozinha/internal-consumption/reviews/{Guid.NewGuid()}",
            new { approved = false, reason = "Não autorizado" });
        Assert.Equal(HttpStatusCode.Forbidden, employeeReview.StatusCode);

        SetBearer(adminToken);
        using var anonymousPending = await AnonymousGetAsync(
            "/api/stock/Cozinha/internal-consumption/reviews");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousPending.StatusCode);

        using var pendingResponse = await _client.GetAsync(
            "/api/stock/Cozinha/internal-consumption/reviews");
        Assert.Equal(HttpStatusCode.OK, pendingResponse.StatusCode);
        var pendingReviews = await pendingResponse.Content
            .ReadFromJsonAsync<List<InternalConsumptionReviewResponse>>(JsonOptions);
        Assert.NotNull(pendingReviews);
        var pendingReview = Assert.Single(pendingReviews);
        Assert.Equal(withdrawalResult.Id, pendingReview.MovementId);
        Assert.Equal(employeeId, pendingReview.CreatedByUserId);

        using var rejectedReview = await _client.PostAsJsonAsync(
            $"/api/stock/Cozinha/internal-consumption/reviews/{pendingReview.Id}",
            new { approved = false, reason = "Quantidade incorreta" });
        Assert.Equal(HttpStatusCode.NoContent, rejectedReview.StatusCode);

        using var adjustment = await _client.PostAsJsonAsync(
            $"/api/stock/Cozinha/products/{kitchenProduct.Id}/adjustments",
            new
            {
                operationId = Guid.NewGuid(),
                compensatesMovementId = withdrawalResult.Id,
                delta = 1,
                justification = "Reposição após rejeição"
            });
        Assert.Equal(HttpStatusCode.OK, adjustment.StatusCode);

        using var kitchenListAfterAdjustment = await _client.GetAsync(
            "/api/stock/Cozinha/products");
        var productsAfterAdjustment = await kitchenListAfterAdjustment.Content
            .ReadFromJsonAsync<List<ProductResponse>>(JsonOptions);
        Assert.NotNull(productsAfterAdjustment);
        Assert.Equal(2, Assert.Single(productsAfterAdjustment).Quantity);
        using var barListAfterKitchenMovement = await _client.GetAsync("/api/stock/Bar/products");
        var barProductsAfterMovement = await barListAfterKitchenMovement.Content
            .ReadFromJsonAsync<List<ProductResponse>>(JsonOptions);
        Assert.NotNull(barProductsAfterMovement);
        Assert.Equal(2, Assert.Single(barProductsAfterMovement).Quantity);

        using var historyResponse = await _client.GetAsync(
            $"/api/stock/Cozinha/products/{kitchenProduct.Id}/movements");
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        var movements = await historyResponse.Content
            .ReadFromJsonAsync<List<StockMovementResponse>>(JsonOptions);
        Assert.NotNull(movements);
        Assert.Contains(movements, movement => movement.Id == withdrawalResult.Id);
        Assert.Contains(movements, movement =>
            movement.Type == StockMovementType.AjusteCompensatorio &&
            movement.CompensatesMovementId == withdrawalResult.Id);
        Assert.Single(movements, movement => movement.OperationId == operationId);

        using var approvedWithdrawal = await _client.PostAsJsonAsync(
            $"/api/stock/Cozinha/products/{kitchenProduct.Id}/withdrawals",
            new
            {
                operationId = Guid.NewGuid(),
                quantity = 1,
                reason = "ConsumoInterno"
            });
        Assert.Equal(HttpStatusCode.OK, approvedWithdrawal.StatusCode);

        using var pendingBeforeApproval = await _client.GetAsync(
            "/api/stock/Cozinha/internal-consumption/reviews");
        var pendingForApproval = await pendingBeforeApproval.Content
            .ReadFromJsonAsync<List<InternalConsumptionReviewResponse>>(JsonOptions);
        Assert.NotNull(pendingForApproval);
        var approval = Assert.Single(pendingForApproval);
        using var approvalResponse = await _client.PostAsJsonAsync(
            $"/api/stock/Cozinha/internal-consumption/reviews/{approval.Id}",
            new { approved = true, reason = "Conferido" });
        Assert.Equal(HttpStatusCode.NoContent, approvalResponse.StatusCode);

        using var noLongerPending = await _client.GetAsync(
            "/api/stock/Cozinha/internal-consumption/reviews");
        Assert.Empty(await noLongerPending.Content
            .ReadFromJsonAsync<List<InternalConsumptionReviewResponse>>(JsonOptions) ?? []);

        using var productAfterApprovalResponse = await _client.GetAsync(
            "/api/stock/Cozinha/products");
        var productsAfterApproval = await productAfterApprovalResponse.Content
            .ReadFromJsonAsync<List<ProductResponse>>(JsonOptions);
        Assert.NotNull(productsAfterApproval);
        Assert.Equal(1, Assert.Single(productsAfterApproval).Quantity);
    }

    [Fact]
    public async Task Concurrent_withdrawals_cannot_make_stock_negative()
    {
        await CreateUserAsync("admin-concurrency@example.com", RoleNames.Admin);
        var employeeToken = await LoginAsync("admin-concurrency@example.com");
        SetBearer(employeeToken);

        using var createProduct = await _client.PostAsJsonAsync(
            "/api/stock/Bar/products",
            new { name = "Última unidade", quantity = 1, salePrice = 1.0, type = "Bebidas" });
        Assert.Equal(HttpStatusCode.Created, createProduct.StatusCode);
        var product = await createProduct.Content.ReadFromJsonAsync<ProductResponse>(JsonOptions);
        Assert.NotNull(product);

        var requests = new[]
        {
            _client.PostAsJsonAsync(
                $"/api/stock/Bar/products/{product.Id}/withdrawals",
                new { operationId = Guid.NewGuid(), quantity = 1, reason = "Perda" }),
            _client.PostAsJsonAsync(
                $"/api/stock/Bar/products/{product.Id}/withdrawals",
                new { operationId = Guid.NewGuid(), quantity = 1, reason = "Perda" })
        };
        var responses = await Task.WhenAll(requests);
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

        using var productListResponse = await _client.GetAsync("/api/stock/Bar/products");
        var products = await productListResponse.Content.ReadFromJsonAsync<List<ProductResponse>>(
            JsonOptions);
        Assert.NotNull(products);
        Assert.Equal(0, Assert.Single(products).Quantity);

        using var historyResponse = await _client.GetAsync(
            $"/api/stock/Bar/products/{product.Id}/movements");
        var movements = await historyResponse.Content.ReadFromJsonAsync<List<StockMovementResponse>>(
            JsonOptions);
        Assert.NotNull(movements);
        Assert.Single(movements, movement => movement.Type == StockMovementType.Retirada);
    }

    private async Task<HttpResponseMessage> AnonymousGetAsync(string uri)
    {
        var authorization = _client.DefaultRequestHeaders.Authorization;
        _client.DefaultRequestHeaders.Authorization = null;
        try
        {
            return await _client.GetAsync(uri);
        }
        finally
        {
            _client.DefaultRequestHeaders.Authorization = authorization;
        }
    }

    private static JsonSerializerOptions JsonOptions { get; } =
        new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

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
        Assert.True(createResult.Succeeded, string.Join("; ", createResult.Errors.Select(error => error.Description)));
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
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        return login.AccessToken;
    }

    private void SetBearer(string token)
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
