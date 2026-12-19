using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Domain.Products;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
    public async Task Login_is_rate_limited_after_too_many_attempts()
    {
        await CreateUserAsync("admin-rate-limit@example.com", RoleNames.Admin);

        HttpStatusCode lastStatus = HttpStatusCode.OK;
        for (var attempt = 0; attempt < 11; attempt++)
        {
            using var response = await _client.PostAsJsonAsync(
                "/api/auth/login",
                new
                {
                    email = "admin-rate-limit@example.com",
                    password = "WrongPassword1!"
                });
            lastStatus = response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, lastStatus);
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

    [Fact]
    public async Task Admin_manages_employees_lifecycle_and_security_headers_are_enforced()
    {
        var adminId = await CreateUserAsync("admin-lifecycle@example.com", RoleNames.Admin);
        var adminToken = await LoginAsync("admin-lifecycle@example.com");

        // Verify security headers and Correlation-Id sanitization
        using (var healthReq = new HttpRequestMessage(HttpMethod.Get, "/health"))
        {
            healthReq.Headers.TryAddWithoutValidation("X-Correlation-Id", "bad id with spaces!");
            using var healthResp = await _client.SendAsync(healthReq);
            Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);
            Assert.Equal("nosniff", healthResp.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("DENY", healthResp.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("no-referrer", healthResp.Headers.GetValues("Referrer-Policy").Single());
            var echoedCorrelation = healthResp.Headers.GetValues("X-Correlation-Id").Single();
            Assert.NotEqual("bad id with spaces!", echoedCorrelation);
        }

        // Create employee
        SetBearer(adminToken);
        using var createResp = await _client.PostAsJsonAsync(
            "/api/accounts/employees",
            new { email = "emp-managed@example.com", password = TestPassword });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<AuthenticatedUserResponse>();
        Assert.NotNull(created);

        // List employees includes created employee and excludes admin
        using var listResp = await _client.GetAsync("/api/accounts/employees");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var employees = await listResp.Content.ReadFromJsonAsync<List<EmployeeAccountResponse>>();
        Assert.NotNull(employees);
        var listed = Assert.Single(employees, item => item.Id == created.Id);
        Assert.True(listed.IsActive);
        Assert.False(listed.IsLockedOut);
        Assert.DoesNotContain(employees, item => item.Id == adminId);

        // Non-admin cannot list, deactivate, reactivate or reset password
        var empToken = await LoginAsync("emp-managed@example.com");
        SetBearer(empToken);
        using (var forbiddenList = await _client.GetAsync("/api/accounts/employees"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbiddenList.StatusCode);
        }
        using (var forbiddenDeact = await _client.PostAsync($"/api/accounts/employees/{created.Id}/deactivate", null))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbiddenDeact.StatusCode);
        }

        // Employee clocks in so we verify EmployeeEmail on Team WorkHours
        var shiftStart = DateTime.UtcNow.AddHours(-1);
        using (var clockIn = await _client.PostAsJsonAsync(
                   "/api/work-hours/me/shift/start",
                   new { operationId = Guid.NewGuid(), atUtc = shiftStart }))
        {
            Assert.Equal(HttpStatusCode.OK, clockIn.StatusCode);
        }

        // Admin cannot deactivate an Admin account via employee endpoint
        SetBearer(adminToken);
        using (var adminSelfDeact = await _client.PostAsync($"/api/accounts/employees/{adminId}/deactivate", null))
        {
            Assert.Equal(HttpStatusCode.Conflict, adminSelfDeact.StatusCode);
        }

        // Team work-hours returns employeeEmail
        using (var teamShiftsResp = await _client.GetAsync(
                   $"/api/work-hours/team?employeeUserId={created.Id}&start={Uri.EscapeDataString(shiftStart.AddDays(-1).ToString("O"))}&end={Uri.EscapeDataString(shiftStart.AddDays(1).ToString("O"))}"))
        {
            Assert.Equal(HttpStatusCode.OK, teamShiftsResp.StatusCode);
            var shifts = await teamShiftsResp.Content.ReadFromJsonAsync<List<WorkShiftResponse>>(JsonOptions);
            Assert.NotNull(shifts);
            var shift = Assert.Single(shifts);
            Assert.Equal("emp-managed@example.com", shift.EmployeeEmail);
        }

        // Deactivate employee -> login and /api/auth/me must return 401
        using var deactResp = await _client.PostAsync(
            $"/api/accounts/employees/{created.Id}/deactivate",
            null);
        Assert.Equal(HttpStatusCode.OK, deactResp.StatusCode);
        var deactivated = await deactResp.Content.ReadFromJsonAsync<EmployeeAccountResponse>();
        Assert.NotNull(deactivated);
        Assert.False(deactivated.IsActive);
        Assert.True(deactivated.IsLockedOut);

        using (var blockedLogin = await _client.PostAsJsonAsync(
                   "/api/auth/login",
                   new { email = "emp-managed@example.com", password = TestPassword }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, blockedLogin.StatusCode);
        }

        SetBearer(empToken);
        foreach (var protectedRoute in new[]
                 {
                     "/api/auth/me",
                     "/api/stock/Bar/products",
                     "/api/tables",
                     $"/api/tables/{Guid.NewGuid()}/orders",
                     "/api/daily-menus/today",
                     "/api/work-hours/me/open"
                 })
        {
            using var blockedResp = await _client.GetAsync(protectedRoute);
            Assert.Equal(HttpStatusCode.Unauthorized, blockedResp.StatusCode);
        }

        // Reactivate employee -> pre-deactivation token stays invalid, new login works again
        SetBearer(adminToken);
        using (var adminStillValid = await _client.GetAsync("/api/stock/Bar/products"))
        {
            Assert.Equal(HttpStatusCode.OK, adminStillValid.StatusCode);
        }

        using var reactResp = await _client.PostAsync(
            $"/api/accounts/employees/{created.Id}/reactivate",
            null);
        Assert.Equal(HttpStatusCode.OK, reactResp.StatusCode);
        var reactivated = await reactResp.Content.ReadFromJsonAsync<EmployeeAccountResponse>();
        Assert.NotNull(reactivated);
        Assert.True(reactivated.IsActive);
        Assert.False(reactivated.IsLockedOut);

        SetBearer(empToken);
        using (var staleTokenAfterReactivate = await _client.GetAsync("/api/stock/Bar/products"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, staleTokenAfterReactivate.StatusCode);
        }

        var reactivatedToken = await LoginAsync("emp-managed@example.com");
        SetBearer(reactivatedToken);
        using (var activeAfterReactivate = await _client.GetAsync("/api/stock/Bar/products"))
        {
            Assert.Equal(HttpStatusCode.OK, activeAfterReactivate.StatusCode);
        }

        // Reset password -> weak password returns 400, strong password succeeds and invalidates old password and old tokens
        SetBearer(adminToken);
        using (var weakReset = await _client.PostAsJsonAsync(
                   $"/api/accounts/employees/{created.Id}/reset-password",
                   new { newPassword = "weak" }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, weakReset.StatusCode);
        }

        const string newPassword = "NewStrongPassword2!";
        using var resetResp = await _client.PostAsJsonAsync(
            $"/api/accounts/employees/{created.Id}/reset-password",
            new { newPassword });
        Assert.Equal(HttpStatusCode.NoContent, resetResp.StatusCode);

        SetBearer(reactivatedToken);
        using (var staleTokenAfterReset = await _client.GetAsync("/api/stock/Bar/products"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, staleTokenAfterReset.StatusCode);
        }

        using (var staleMeAfterReset = await _client.GetAsync("/api/auth/me"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, staleMeAfterReset.StatusCode);
        }

        using (var oldPwdLogin = await _client.PostAsJsonAsync(
                   "/api/auth/login",
                   new { email = "emp-managed@example.com", password = TestPassword }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, oldPwdLogin.StatusCode);
        }

        using (var newPwdLogin = await _client.PostAsJsonAsync(
                   "/api/auth/login",
                   new { email = "emp-managed@example.com", password = newPassword }))
        {
            Assert.Equal(HttpStatusCode.OK, newPwdLogin.StatusCode);
            var refreshedLogin = await newPwdLogin.Content.ReadFromJsonAsync<LoginResponse>();
            Assert.NotNull(refreshedLogin);
            SetBearer(refreshedLogin.AccessToken);
            using var activeAfterReset = await _client.GetAsync("/api/stock/Bar/products");
            Assert.Equal(HttpStatusCode.OK, activeAfterReset.StatusCode);
        }

        // DemoController returns 404 in Production environment
        await using var prodFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Authentication:Jwt:SigningKey", AuthApiFactory.SigningKey);
            builder.UseSetting("Security:RequireHttps", "false");
        });
        string prodToken;
        using (var prodScope = prodFactory.Services.CreateScope())
        {
            var prodDb = prodScope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
            await prodDb.Database.EnsureCreatedAsync();
            var prodRoleManager = prodScope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            if (!await prodRoleManager.RoleExistsAsync(RoleNames.Admin))
            {
                await prodRoleManager.CreateAsync(new IdentityRole<Guid>(RoleNames.Admin));
            }

            var prodUserManager = prodScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var prodAdmin = await prodUserManager.FindByEmailAsync("prod-admin@example.com");
            if (prodAdmin is null)
            {
                prodAdmin = new ApplicationUser
                {
                    Email = "prod-admin@example.com",
                    UserName = "prod-admin@example.com"
                };
                Assert.True((await prodUserManager.CreateAsync(prodAdmin, TestPassword)).Succeeded);
                await prodUserManager.AddToRoleAsync(prodAdmin, RoleNames.Admin);
            }

            prodToken = prodScope.ServiceProvider
                .GetRequiredService<JwtTokenService>()
                .CreateToken(prodAdmin, [RoleNames.Admin])
                .Token;
        }

        using var prodClient = prodFactory.CreateClient();
        prodClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", prodToken);
        using var prodDemo = await prodClient.GetAsync("/api/demo/greeting");
        Assert.Equal(HttpStatusCode.NotFound, prodDemo.StatusCode);
    }

    [Fact]
    public async Task Product_image_url_and_multipart_upload_validate_signatures_and_serve_files()
    {
        await CreateUserAsync("admin-images@example.com", RoleNames.Admin);
        await CreateUserAsync("emp-images@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("admin-images@example.com");
        var empToken = await LoginAsync("emp-images@example.com");

        SetBearer(adminToken);

        // 1. Unsafe javascript: URL is rejected with 400
        using (var unsafeCreate = await _client.PostAsJsonAsync(
                   "/api/stock/Bar/products",
                   new
                   {
                       name = "Coca-Cola",
                       quantity = 10,
                       salePrice = 6.50m,
                       type = "Bebidas",
                       imageUrl = "javascript:alert(1)"
                   }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, unsafeCreate.StatusCode);
        }

        // 2. Valid https imageUrl succeeds
        using var createResp = await _client.PostAsJsonAsync(
            "/api/stock/Bar/products",
            new
            {
                name = "Coca-Cola Lata 350ml",
                quantity = 24,
                salePrice = 6.50m,
                type = "Bebidas",
                imageUrl = "https://cdn.example.com/coca.png"
            });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var product = await createResp.Content.ReadFromJsonAsync<ProductResponse>(JsonOptions);
        Assert.NotNull(product);
        Assert.Equal("https://cdn.example.com/coca.png", product.ImageUrl);

        // 3. Employee cannot upload image (403 Forbidden)
        SetBearer(empToken);
        using (var empForm = new MultipartFormDataContent())
        {
            empForm.Add(new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4]), "file", "coca.png");
            using var empUpload = await _client.PostAsync($"/api/stock/Bar/products/{product.Id}/image", empForm);
            Assert.Equal(HttpStatusCode.Forbidden, empUpload.StatusCode);
        }

        // 4. Admin fake file with .png name but text bytes is rejected (400 BadRequest)
        SetBearer(adminToken);
        using (var fakeForm = new MultipartFormDataContent())
        {
            fakeForm.Add(new ByteArrayContent("not-an-image-payload"u8.ToArray()), "file", "fake.png");
            using var fakeUpload = await _client.PostAsync($"/api/stock/Bar/products/{product.Id}/image", fakeForm);
            Assert.Equal(HttpStatusCode.BadRequest, fakeUpload.StatusCode);
        }

        // 5. Valid PNG magic bytes upload succeeds and serves static file
        byte[] validPngHeader =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52
        ];
        string uploadedUrl;
        using (var pngForm = new MultipartFormDataContent())
        {
            pngForm.Add(new ByteArrayContent(validPngHeader), "file", "coca.png");
            using var uploadResp = await _client.PostAsync($"/api/stock/Bar/products/{product.Id}/image", pngForm);
            Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
            var updated = await uploadResp.Content.ReadFromJsonAsync<ProductResponse>(JsonOptions);
            Assert.NotNull(updated);
            Assert.NotNull(updated.ImageUrl);
            Assert.StartsWith("/uploads/products/", updated.ImageUrl);
            Assert.EndsWith(".png", updated.ImageUrl);
            uploadedUrl = updated.ImageUrl!;
        }

        using (var staticGet = await _client.GetAsync(uploadedUrl))
        {
            Assert.Equal(HttpStatusCode.OK, staticGet.StatusCode);
            Assert.Equal("nosniff", staticGet.Headers.GetValues("X-Content-Type-Options").Single());
        }

        // 6. Removing image clears ImageUrl and removes local file
        using (var deleteImgResp = await _client.DeleteAsync($"/api/stock/Bar/products/{product.Id}/image"))
        {
            Assert.Equal(HttpStatusCode.OK, deleteImgResp.StatusCode);
            var cleared = await deleteImgResp.Content.ReadFromJsonAsync<ProductResponse>(JsonOptions);
            Assert.NotNull(cleared);
            Assert.Null(cleared.ImageUrl);
        }

        using (var deletedStaticGet = await _client.GetAsync(uploadedUrl))
        {
            Assert.Equal(HttpStatusCode.NotFound, deletedStaticGet.StatusCode);
        }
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
