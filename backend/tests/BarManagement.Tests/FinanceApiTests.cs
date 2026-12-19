using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Application.Reports;
using BarManagement.Domain.Finance;
using BarManagement.Domain.Orders;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BarManagement.Tests;

public sealed class FinanceApiTests : IAsyncLifetime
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
    public async Task Finance_requires_admin_and_authorizes_employee_with_403()
    {
        await CreateUserAsync("finance-admin@example.com", RoleNames.Admin);
        await CreateUserAsync("finance-employee@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("finance-admin@example.com");
        var employeeToken = await LoginAsync("finance-employee@example.com");

        using (var anonymousResponse = await _client.GetAsync("/api/finance/entries"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        }

        SetBearer(employeeToken);
        using (var employeeResponse = await _client.GetAsync("/api/finance/entries"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, employeeResponse.StatusCode);
        }

        SetBearer(adminToken);
        using var adminResponse = await _client.GetAsync("/api/finance/categories");
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
    }

    [Fact]
    public async Task Validated_sale_creates_pending_receivable_partial_and_full_payments_are_idempotent()
    {
        await CreateUserAsync("finance-sale-admin@example.com", RoleNames.Admin);
        await CreateUserAsync("finance-sale-employee@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("finance-sale-admin@example.com");
        var employeeToken = await LoginAsync("finance-sale-employee@example.com");

        SetBearer(adminToken);
        using var tableResponse = await _client.PostAsJsonAsync(
            "/api/tables",
            new { name = "Mesa Financeiro" });
        Assert.Equal(HttpStatusCode.Created, tableResponse.StatusCode);
        var table = await tableResponse.Content.ReadFromJsonAsync<RestaurantTableResponse>(JsonOptions);
        Assert.NotNull(table);

        using var dishResponse = await _client.PostAsJsonAsync(
            "/api/menu/dishes",
            new { name = "Prato Financeiro", salePrice = 100.00m });
        Assert.Equal(HttpStatusCode.Created, dishResponse.StatusCode);
        var dish = await dishResponse.Content.ReadFromJsonAsync<MenuDishResponse>(JsonOptions);
        Assert.NotNull(dish);

        SetBearer(employeeToken);
        using var orderResponse = await _client.PostAsync(
            $"/api/tables/{table.Id}/orders",
            content: null);
        Assert.Equal(HttpStatusCode.Created, orderResponse.StatusCode);
        var order = await orderResponse.Content.ReadFromJsonAsync<DiningOrderResponse>(JsonOptions);
        Assert.NotNull(order);

        using var itemResponse = await _client.PostAsJsonAsync(
            $"/api/orders/{order.Id}/items",
            new { operationId = Guid.NewGuid(), menuDishId = dish.Id, quantity = 1 });
        Assert.Equal(HttpStatusCode.OK, itemResponse.StatusCode);

        using var closeResponse = await _client.PostAsync(
            $"/api/orders/{order.Id}/close",
            content: null);
        Assert.Equal(HttpStatusCode.OK, closeResponse.StatusCode);
        var sale = await closeResponse.Content.ReadFromJsonAsync<SaleResponse>(JsonOptions);
        Assert.NotNull(sale);
        Assert.Equal(SaleStatus.Pendente, sale.Status);

        SetBearer(adminToken);
        using (var beforeValidation = await _client.GetAsync(
                   "/api/finance/entries?kind=Receber"))
        {
            Assert.Equal(HttpStatusCode.OK, beforeValidation.StatusCode);
            var entries = await beforeValidation.Content.ReadFromJsonAsync<List<FinancialEntryResponse>>(JsonOptions);
            Assert.DoesNotContain(entries!, entry => entry.SaleId == sale.Id);
        }

        using var validationResponse = await _client.PostAsJsonAsync(
            $"/api/sales/{sale.Id}/validate",
            new { reason = "Venda conferida" });
        Assert.Equal(HttpStatusCode.OK, validationResponse.StatusCode);

        using var afterValidation = await _client.GetAsync(
            "/api/finance/entries?kind=Receber");
        Assert.Equal(HttpStatusCode.OK, afterValidation.StatusCode);
        var receivables = await afterValidation.Content.ReadFromJsonAsync<List<FinancialEntryResponse>>(JsonOptions);
        var receivable = Assert.Single(receivables!, entry => entry.SaleId == sale.Id);
        Assert.Equal(FinancialEntryStatus.Pendente, receivable.Status);
        Assert.Equal(100m, receivable.Amount);
        Assert.Equal(0m, receivable.PaidAmount);
        Assert.Equal(100m, receivable.RemainingAmount);

        var firstOperationId = Guid.NewGuid();
        using var partialResponse = await _client.PostAsJsonAsync(
            $"/api/finance/entries/{receivable.Id}/payments",
            new
            {
                operationId = firstOperationId,
                amount = 40m,
                method = "PIX",
                paidAtUtc = DateTime.UtcNow,
                note = "Entrada parcial"
            });
        Assert.Equal(HttpStatusCode.OK, partialResponse.StatusCode);

        using var partialReplay = await _client.PostAsJsonAsync(
            $"/api/finance/entries/{receivable.Id}/payments",
            new
            {
                operationId = firstOperationId,
                amount = 40m,
                method = "PIX",
                paidAtUtc = DateTime.UtcNow,
                note = "Entrada parcial"
            });
        Assert.Equal(HttpStatusCode.OK, partialReplay.StatusCode);

        using var partialEntryResponse = await _client.GetAsync(
            $"/api/finance/entries/{receivable.Id}");
        var partialEntry = await partialEntryResponse.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(partialEntry);
        Assert.Equal(FinancialEntryStatus.Parcial, partialEntry.Status);
        Assert.Equal(40m, partialEntry.PaidAmount);
        Assert.Equal(60m, partialEntry.RemainingAmount);
        Assert.Single(partialEntry.Payments);

        using var fullPayment = await _client.PostAsJsonAsync(
            $"/api/finance/entries/{receivable.Id}/payments",
            new
            {
                operationId = Guid.NewGuid(),
                amount = 60m,
                method = "CartaoCredito",
                paidAtUtc = DateTime.UtcNow,
                note = "Saldo"
            });
        Assert.Equal(HttpStatusCode.OK, fullPayment.StatusCode);

        using var paidEntryResponse = await _client.GetAsync(
            $"/api/finance/entries/{receivable.Id}");
        var paidEntry = await paidEntryResponse.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(paidEntry);
        Assert.Equal(FinancialEntryStatus.Pago, paidEntry.Status);
        Assert.Equal(100m, paidEntry.PaidAmount);
        Assert.Equal(0m, paidEntry.RemainingAmount);
        Assert.Equal(2, paidEntry.Payments.Count);

        var estornoOperationId = Guid.NewGuid();
        var firstPayment = paidEntry.Payments.First();
        var lastPayment = paidEntry.Payments.Last();
        using var estornoResponse = await _client.PostAsJsonAsync(
            $"/api/finance/payments/{lastPayment.Id}/estornar",
            new { operationId = estornoOperationId, reason = "Cartao estornado" });
        Assert.Equal(HttpStatusCode.OK, estornoResponse.StatusCode);
        var firstEstornoBody = await estornoResponse.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(firstEstornoBody);
        Assert.Equal(receivable.Id, firstEstornoBody.Id);
        Assert.Equal(FinancialEntryStatus.Parcial, firstEstornoBody.Status);
        Assert.Equal(40m, firstEstornoBody.PaidAmount);
        Assert.Equal(60m, firstEstornoBody.RemainingAmount);
        Assert.Equal(2, firstEstornoBody.Payments.Count);
        Assert.Single(firstEstornoBody.Payments, payment => payment.Status == FinancialPaymentStatus.Estornado);

        using var estornoReplay = await _client.PostAsJsonAsync(
            $"/api/finance/payments/{lastPayment.Id}/estornar",
            new { operationId = estornoOperationId, reason = "Cartao estornado" });
        Assert.Equal(HttpStatusCode.OK, estornoReplay.StatusCode);
        var replayEstornoBody = await estornoReplay.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(replayEstornoBody);
        Assert.Equal(firstEstornoBody.Id, replayEstornoBody.Id);
        Assert.Equal(firstEstornoBody.Status, replayEstornoBody.Status);
        Assert.Equal(firstEstornoBody.PaidAmount, replayEstornoBody.PaidAmount);
        Assert.Equal(firstEstornoBody.RemainingAmount, replayEstornoBody.RemainingAmount);
        Assert.Equal(2, replayEstornoBody.Payments.Count);
        Assert.Single(replayEstornoBody.Payments, payment => payment.Status == FinancialPaymentStatus.Estornado);

        // Reusing same estorno operationId on another payment or entry operation must return 409
        using (var reuseOnOtherPayment = await _client.PostAsJsonAsync(
                   $"/api/finance/payments/{firstPayment.Id}/estornar",
                   new { operationId = estornoOperationId, reason = "Tentativa em outro pagamento" }))
        {
            Assert.Equal(HttpStatusCode.Conflict, reuseOnOtherPayment.StatusCode);
        }

        using (var reuseOnEntryAdjustment = await _client.PostAsJsonAsync(
                   $"/api/finance/entries/{receivable.Id}/adjustments",
                   new { operationId = estornoOperationId, amountDelta = 10m, reason = "Tentativa em lancamento" }))
        {
            Assert.Equal(HttpStatusCode.Conflict, reuseOnEntryAdjustment.StatusCode);
        }

        // Reversing an already reversed payment with a new operationId must return 409
        using (var doubleEstorno = await _client.PostAsJsonAsync(
                   $"/api/finance/payments/{lastPayment.Id}/estornar",
                   new { operationId = Guid.NewGuid(), reason = "Segundo estorno" }))
        {
            Assert.Equal(HttpStatusCode.Conflict, doubleEstorno.StatusCode);
        }

        using var estornadoEntryResponse = await _client.GetAsync(
            $"/api/finance/entries/{receivable.Id}");
        var estornadoEntry = await estornadoEntryResponse.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(estornadoEntry);
        Assert.Equal(FinancialEntryStatus.Parcial, estornadoEntry.Status);
        Assert.Equal(40m, estornadoEntry.PaidAmount);
        Assert.Equal(2, estornadoEntry.Payments.Count);
        Assert.Single(estornadoEntry.Payments, payment => payment.Status == FinancialPaymentStatus.Estornado);
    }

    [Fact]
    public async Task Payable_supports_adjustment_cancel_and_cancel_does_not_delete_history()
    {
        await CreateUserAsync("finance-payable-admin@example.com", RoleNames.Admin);
        var adminToken = await LoginAsync("finance-payable-admin@example.com");
        SetBearer(adminToken);

        using var categoriesResponse = await _client.GetAsync(
            "/api/finance/categories?kind=Despesa");
        Assert.Equal(HttpStatusCode.OK, categoriesResponse.StatusCode);
        var categories = await categoriesResponse.Content.ReadFromJsonAsync<List<FinancialCategoryResponse>>(JsonOptions);
        Assert.NotNull(categories);
        var category = Assert.Single(categories!, item => item.Name == "Operacionais");

        var now = DateTime.UtcNow;
        using var payableResponse = await _client.PostAsJsonAsync(
            "/api/finance/payables",
            new
            {
                categoryId = category.Id,
                description = "Conta de internet",
                amount = 150m,
                competenceDateUtc = now,
                dueDateUtc = now.AddDays(10),
                supplier = "Provedor local"
            });
        Assert.Equal(HttpStatusCode.Created, payableResponse.StatusCode);
        var payable = await payableResponse.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(payable);

        using var adjustmentResponse = await _client.PostAsJsonAsync(
            $"/api/finance/entries/{payable.Id}/adjustments",
            new
            {
                operationId = Guid.NewGuid(),
                amountDelta = 25m,
                reason = "Taxa adicional"
            });
        Assert.Equal(HttpStatusCode.OK, adjustmentResponse.StatusCode);

        using var adjustedResponse = await _client.GetAsync(
            $"/api/finance/entries/{payable.Id}");
        var adjusted = await adjustedResponse.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(adjusted);
        Assert.Equal(175m, adjusted.AdjustedAmount);
        Assert.Single(adjusted.Adjustments);

        using var cancelResponse = await _client.PostAsJsonAsync(
            $"/api/finance/entries/{payable.Id}/cancel",
            new { reason = "Conta emitida incorretamente" });
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);

        using var cancelledResponse = await _client.GetAsync(
            $"/api/finance/entries/{payable.Id}");
        var cancelled = await cancelledResponse.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(cancelled);
        Assert.Equal(FinancialEntryStatus.Cancelado, cancelled.Status);
        Assert.Equal(175m, cancelled.AdjustedAmount);
        Assert.NotNull(cancelled.CancellationReason);
        Assert.Single(cancelled.Adjustments);
    }

    [Fact]
    public async Task Default_revenue_category_is_protected_overdue_query_is_pure_and_concurrent_payments_do_not_overpay()
    {
        var adminId = await CreateUserAsync("finance-hardening-admin@example.com", RoleNames.Admin);
        var adminToken = await LoginAsync("finance-hardening-admin@example.com");
        SetBearer(adminToken);

        // 1. Default sales revenue category cannot be deactivated (409 Conflict)
        using var protectedDelete = await _client.DeleteAsync(
            $"/api/finance/categories/{FinancialCategory.DefaultSalesRevenueCategoryId}");
        Assert.Equal(HttpStatusCode.Conflict, protectedDelete.StatusCode);

        // Custom category can still be deactivated
        using var customCatResp = await _client.PostAsJsonAsync(
            "/api/finance/categories",
            new { name = "Despesa temporaria", kind = "Despesa" });
        Assert.Equal(HttpStatusCode.Created, customCatResp.StatusCode);
        var customCat = await customCatResp.Content.ReadFromJsonAsync<FinancialCategoryResponse>(JsonOptions);
        Assert.NotNull(customCat);

        using var customDelete = await _client.DeleteAsync($"/api/finance/categories/{customCat.Id}");
        Assert.Equal(HttpStatusCode.NoContent, customDelete.StatusCode);

        // 2. Insert an entry stored as Pendente in DB whose DueDateUtc passed 2 days ago
        var expenseCategoryId = new Guid("20000000-0000-0000-0000-000000000001");
        Guid overdueEntryId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
            var overdue = FinancialEntry.CreatePayable(
                expenseCategoryId,
                "Aluguel atrasado",
                100m,
                DateTime.UtcNow.AddDays(-5),
                DateTime.UtcNow.AddDays(-2),
                adminId,
                supplier: null);
            overdueEntryId = overdue.Id;
            db.FinancialEntries.Add(overdue);
            await db.SaveChangesAsync();
            Assert.Equal(FinancialEntryStatus.Pendente, overdue.Status);
        }

        // Direct GET ?status=Vencido immediately finds it without prior unfiltered GET
        using var overdueListResp = await _client.GetAsync("/api/finance/entries?status=Vencido");
        Assert.Equal(HttpStatusCode.OK, overdueListResp.StatusCode);
        var overdueList = await overdueListResp.Content.ReadFromJsonAsync<List<FinancialEntryResponse>>(JsonOptions);
        Assert.NotNull(overdueList);
        var foundOverdue = Assert.Single(overdueList, item => item.Id == overdueEntryId);
        Assert.Equal(FinancialEntryStatus.Vencido, foundOverdue.Status);

        // Direct GET ?status=Pendente excludes it
        using var pendingListResp = await _client.GetAsync("/api/finance/entries?status=Pendente");
        var pendingList = await pendingListResp.Content.ReadFromJsonAsync<List<FinancialEntryResponse>>(JsonOptions);
        Assert.DoesNotContain(pendingList!, item => item.Id == overdueEntryId);

        // Verify GET did NOT mutate stored status in DB
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
            var rawStatus = await db.FinancialEntries
                .AsNoTracking()
                .Where(item => item.Id == overdueEntryId)
                .Select(item => item.Status)
                .SingleAsync();
            Assert.Equal(FinancialEntryStatus.Pendente, rawStatus);
        }

        // 3. Adjustment replay conflict check
        var adjOpId = Guid.NewGuid();
        using (var adj1 = await _client.PostAsJsonAsync(
                   $"/api/finance/entries/{overdueEntryId}/adjustments",
                   new { operationId = adjOpId, amountDelta = 20m, reason = "Juros" }))
        {
            Assert.Equal(HttpStatusCode.OK, adj1.StatusCode);
        }
        using (var adjConflict = await _client.PostAsJsonAsync(
                   $"/api/finance/entries/{overdueEntryId}/adjustments",
                   new { operationId = adjOpId, amountDelta = 50m, reason = "Juros adulterados" }))
        {
            Assert.Equal(HttpStatusCode.Conflict, adjConflict.StatusCode);
        }

        // 4. Concurrent payments on 120m entry: two concurrent 80m payments -> 1 OK, 1 Conflict (409)
        var paymentTasks = new[]
        {
            _client.PostAsJsonAsync(
                $"/api/finance/entries/{overdueEntryId}/payments",
                new { operationId = Guid.NewGuid(), amount = 80m, method = "PIX", paidAtUtc = DateTime.UtcNow }),
            _client.PostAsJsonAsync(
                $"/api/finance/entries/{overdueEntryId}/payments",
                new { operationId = Guid.NewGuid(), amount = 80m, method = "Dinheiro", paidAtUtc = DateTime.UtcNow })
        };
        var paymentResponses = await Task.WhenAll(paymentTasks);
        try
        {
            Assert.Single(paymentResponses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Single(paymentResponses, r => r.StatusCode == HttpStatusCode.Conflict);
        }
        finally
        {
            foreach (var r in paymentResponses) r.Dispose();
        }

        using var afterConcurrentResp = await _client.GetAsync($"/api/finance/entries/{overdueEntryId}");
        var afterConcurrent = await afterConcurrentResp.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(afterConcurrent);
        Assert.Equal(80m, afterConcurrent.PaidAmount);
        Assert.Equal(40m, afterConcurrent.RemainingAmount);
    }

    [Fact]
    public async Task Due_date_boundary_follows_America_Sao_Paulo_across_entries_and_dashboard()
    {
        var fakeClock = new ControllableTimeProvider(
            new DateTimeOffset(2026, 12, 19, 20, 59, 0, TimeSpan.FromHours(-3)));

        await using var timedFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(fakeClock);
            });
        });
        using var timedClient = timedFactory.CreateClient();

        await CreateUserAsync("finance-tz-admin@example.com", RoleNames.Admin);
        using var loginResp = await timedClient.PostAsJsonAsync(
            "/api/auth/login",
            new { email = "finance-tz-admin@example.com", password = TestPassword });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var login = await loginResp.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        Assert.NotNull(login);
        timedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.AccessToken);

        var expenseCategoryId = new Guid("20000000-0000-0000-0000-000000000001");
        // Web sends saoPauloDateStartUtc("2026-12-19") => 2026-12-19T03:00:00Z (00:00:00-03:00)
        var dueDayDStartUtc = new DateTime(2026, 12, 19, 3, 0, 0, DateTimeKind.Utc);

        using var createResp = await timedClient.PostAsJsonAsync(
            "/api/finance/payables",
            new
            {
                categoryId = expenseCategoryId,
                description = "Conta vencendo hoje em SP",
                amount = 120m,
                competenceDateUtc = fakeClock.GetUtcNow().UtcDateTime,
                dueDateUtc = dueDayDStartUtc,
                supplier = "Fornecedor SP"
            });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(FinancialEntryStatus.Pendente, created.Status);

        // 1. At 20:59 Sao Paulo on day D (23:59 UTC on day D): still Pendente
        await AssertEntryOverdueStateAsync(
            timedClient,
            created.Id,
            expectedStatus: FinancialEntryStatus.Pendente,
            expectedOverduePayables: 0m);

        // 2. At 21:30 Sao Paulo on day D (00:30 UTC on day D+1): MUST remain Pendente, not flip at 21h SP!
        fakeClock.SetUtcNow(new DateTimeOffset(2026, 12, 19, 21, 30, 0, TimeSpan.FromHours(-3)));
        await AssertEntryOverdueStateAsync(
            timedClient,
            created.Id,
            expectedStatus: FinancialEntryStatus.Pendente,
            expectedOverduePayables: 0m);

        // Creating another payable for day D after 21:00 SP (when UTC is already D+1) must also validate & stay Pendente
        using (var lateEveningCreate = await timedClient.PostAsJsonAsync(
                   "/api/finance/payables",
                   new
                   {
                       categoryId = expenseCategoryId,
                       description = "Conta lancada apos 21h SP",
                       amount = 80m,
                       competenceDateUtc = fakeClock.GetUtcNow().UtcDateTime,
                       dueDateUtc = dueDayDStartUtc
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, lateEveningCreate.StatusCode);
            var lateCreated = await lateEveningCreate.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
            Assert.NotNull(lateCreated);
            Assert.Equal(FinancialEntryStatus.Pendente, lateCreated.Status);
        }

        // 3. At 23:59:59 Sao Paulo on day D (02:59:59 UTC on day D+1): still Pendente
        fakeClock.SetUtcNow(new DateTimeOffset(2026, 12, 19, 23, 59, 59, TimeSpan.FromHours(-3)));
        await AssertEntryOverdueStateAsync(
            timedClient,
            created.Id,
            expectedStatus: FinancialEntryStatus.Pendente,
            expectedOverduePayables: 0m);

        // 4. At 00:00:00 Sao Paulo on day D+1 (03:00:00 UTC on day D+1): transitions to Vencido
        fakeClock.SetUtcNow(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.FromHours(-3)));
        await AssertEntryOverdueStateAsync(
            timedClient,
            created.Id,
            expectedStatus: FinancialEntryStatus.Vencido,
            expectedOverduePayables: 200m);
    }

    private static async Task AssertEntryOverdueStateAsync(
        HttpClient client,
        Guid entryId,
        FinancialEntryStatus expectedStatus,
        decimal expectedOverduePayables)
    {
        using var entryResp = await client.GetAsync($"/api/finance/entries/{entryId}");
        Assert.Equal(HttpStatusCode.OK, entryResp.StatusCode);
        var entry = await entryResp.Content.ReadFromJsonAsync<FinancialEntryResponse>(JsonOptions);
        Assert.NotNull(entry);
        Assert.Equal(expectedStatus, entry.Status);

        using var pendingResp = await client.GetAsync("/api/finance/entries?status=Pendente");
        var pendingEntries = await pendingResp.Content.ReadFromJsonAsync<List<FinancialEntryResponse>>(JsonOptions);
        Assert.NotNull(pendingEntries);

        using var overdueResp = await client.GetAsync("/api/finance/entries?status=Vencido");
        var overdueEntries = await overdueResp.Content.ReadFromJsonAsync<List<FinancialEntryResponse>>(JsonOptions);
        Assert.NotNull(overdueEntries);

        if (expectedStatus == FinancialEntryStatus.Pendente)
        {
            Assert.Contains(pendingEntries, item => item.Id == entryId);
            Assert.DoesNotContain(overdueEntries, item => item.Id == entryId);
        }
        else
        {
            Assert.Contains(overdueEntries, item => item.Id == entryId);
            Assert.DoesNotContain(pendingEntries, item => item.Id == entryId);
        }

        using var dashboardResp = await client.GetAsync(
            "/api/reports/finance/dashboard?start=2026-12-01T03:00:00Z&end=2027-01-01T03:00:00Z");
        Assert.Equal(HttpStatusCode.OK, dashboardResp.StatusCode);
        var dashboard = await dashboardResp.Content.ReadFromJsonAsync<FinanceDashboardResponse>(JsonOptions);
        Assert.NotNull(dashboard);
        Assert.Equal(expectedOverduePayables, dashboard.OverduePayables);
    }

    private sealed class ControllableTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public ControllableTimeProvider(DateTimeOffset initialUtcNow)
        {
            _utcNow = initialUtcNow.ToUniversalTime();
        }

        public void SetUtcNow(DateTimeOffset value)
        {
            _utcNow = value.ToUniversalTime();
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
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

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
