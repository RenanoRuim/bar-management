using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BarManagement.Api.Security;
using BarManagement.Application.Reports;
using BarManagement.Domain.Finance;
using BarManagement.Domain.Orders;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BarManagement.Tests;

public sealed class FinanceReportApiTests : IAsyncLifetime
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
    public async Task Reports_require_admin_and_validate_period()
    {
        await CreateUserAsync("reports-admin@example.com", RoleNames.Admin);
        await CreateUserAsync("reports-employee@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("reports-admin@example.com");
        var employeeToken = await LoginAsync("reports-employee@example.com");

        using (var anonymousResponse = await _client.GetAsync(
                   "/api/reports/finance/dashboard?start=2026-12-01T00:00:00Z&end=2026-12-31T00:00:00Z"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        }

        SetBearer(employeeToken);
        using (var employeeResponse = await _client.GetAsync(
                   "/api/reports/finance/dashboard?start=2026-12-01T00:00:00Z&end=2026-12-31T00:00:00Z"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, employeeResponse.StatusCode);
        }

        SetBearer(adminToken);
        using var missingResponse = await _client.GetAsync(
            "/api/reports/finance/dashboard");
        Assert.Equal(HttpStatusCode.BadRequest, missingResponse.StatusCode);

        using var reversedResponse = await _client.GetAsync(
            "/api/reports/finance/dashboard?start=2026-12-31T00:00:00Z&end=2026-12-01T00:00:00Z");
        Assert.Equal(HttpStatusCode.BadRequest, reversedResponse.StatusCode);

        using var tooLongResponse = await _client.GetAsync(
            "/api/reports/finance/dashboard?start=2025-01-01T00:00:00Z&end=2026-12-31T00:00:00Z");
        Assert.Equal(HttpStatusCode.BadRequest, tooLongResponse.StatusCode);

        using var adminResponse = await _client.GetAsync(
            "/api/reports/finance/dashboard?start=2026-12-01T00:00:00Z&end=2027-01-01T00:00:00Z");
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
    }

    [Fact]
    public async Task Dashboard_separates_validated_pending_and_cash_from_competence()
    {
        var adminId = await CreateUserAsync("reports-data-admin@example.com", RoleNames.Admin);
        var adminToken = await LoginAsync("reports-data-admin@example.com");
        SetBearer(adminToken);

        var start = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();

        var table = RestaurantTable.Create("Mesa Relatorio", adminId);
        var order = DiningOrder.Create(table.Id, adminId);
        await dbContext.RestaurantTables.AddAsync(table);
        await dbContext.DiningOrders.AddAsync(order);

        var validatedSale = Sale.Create(order.Id, 100m, adminId);
        validatedSale.Review(adminId, validated: true, "Validada");
        var pendingSale = Sale.Create(order.Id, 50m, adminId);
        var returnedSale = Sale.Create(order.Id, 25m, adminId);
        returnedSale.Review(adminId, validated: false, "Devolver");
        await dbContext.Sales.AddRangeAsync(
            validatedSale,
            pendingSale,
            returnedSale);

        var categories = await dbContext.FinancialCategories
            .Where(category => category.IsActive)
            .ToListAsync();
        var receivableCategory = Assert.Single(categories, category => category.Name == "Vendas");
        var payableCategory = Assert.Single(categories, category => category.Name == "Operacionais");

        var receivable = FinancialEntry.CreateReceivableForSale(
            receivableCategory.Id,
            validatedSale.Id,
            "Recebivel da venda",
            100m,
            new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            adminId);
        var payable = FinancialEntry.CreatePayable(
            payableCategory.Id,
            "Conta de fornecedor",
            60m,
            new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc),
            adminId,
            "Fornecedor");
        await dbContext.FinancialEntries.AddRangeAsync(receivable, payable);

        var partialReceipt = FinancialPayment.Create(
            receivable.Id,
            Guid.NewGuid(),
            40m,
            PaymentMethod.PIX,
            new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc),
            adminId,
            "Parcial");
        var payablePayment = FinancialPayment.Create(
            payable.Id,
            Guid.NewGuid(),
            60m,
            PaymentMethod.Dinheiro,
            new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc),
            adminId,
            "Pago");
        await dbContext.FinancialPayments.AddRangeAsync(partialReceipt, payablePayment);

        await dbContext.SaveChangesAsync();

        using var response = await _client.GetAsync(
            "/api/reports/finance/dashboard?start=2026-12-01T00:00:00Z&end=2027-01-01T00:00:00Z");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dashboard = await response.Content.ReadFromJsonAsync<FinanceDashboardResponse>();
        Assert.NotNull(dashboard);

        Assert.Equal("BRL", dashboard.Currency);
        Assert.Equal(100m, dashboard.ValidatedSales);
        Assert.Equal(50m, dashboard.PendingSales);
        Assert.Equal(1, dashboard.PendingSalesCount);
        Assert.Equal(25m, dashboard.ReturnedSales);
        Assert.Equal(1, dashboard.ReturnedSalesCount);
        Assert.Equal(100m, dashboard.CompetenceReceipts);
        Assert.Equal(60m, dashboard.CompetencePayments);
        Assert.Equal(40m, dashboard.CashInflows);
        Assert.Equal(60m, dashboard.CashOutflows);
        Assert.Equal(60m, dashboard.ReceivablesOutstanding);
        Assert.Equal(0m, dashboard.PayablesOutstanding);
        Assert.Contains(
            dashboard.CashInflowsByMethod,
            group => group.Label == "PIX" && group.Amount == 40m);
        Assert.Contains(
            dashboard.CashOutflowsByMethod,
            group => group.Label == "Dinheiro" && group.Amount == 60m);
    }

    [Fact]
    public async Task Estornado_payment_is_excluded_from_cash_inflows()
    {
        var adminId = await CreateUserAsync("reports-estorno-admin@example.com", RoleNames.Admin);
        var adminToken = await LoginAsync("reports-estorno-admin@example.com");
        SetBearer(adminToken);

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
        var table = RestaurantTable.Create("Mesa Estorno", adminId);
        var order = DiningOrder.Create(table.Id, adminId);
        await dbContext.RestaurantTables.AddAsync(table);
        await dbContext.DiningOrders.AddAsync(order);
        var sale = Sale.Create(order.Id, 200m, adminId);
        sale.Review(adminId, true, "Validada");
        await dbContext.Sales.AddAsync(sale);

        var category = await dbContext.FinancialCategories
            .SingleAsync(item => item.Name == "Vendas");
        var receivable = FinancialEntry.CreateReceivableForSale(
            category.Id,
            sale.Id,
            "Recebivel estornado",
            200m,
            DateTime.UtcNow,
            adminId);
        await dbContext.FinancialEntries.AddAsync(receivable);

        var payment = FinancialPayment.Create(
            receivable.Id,
            Guid.NewGuid(),
            200m,
            PaymentMethod.PIX,
            DateTime.UtcNow,
            adminId,
            "Estorno posterior");
        payment.Estornar(adminId, "Pagamento estornado", Guid.NewGuid());
        await dbContext.FinancialPayments.AddAsync(payment);
        await dbContext.SaveChangesAsync();

        using var response = await _client.GetAsync(
            "/api/reports/finance/dashboard?start=2026-12-01T00:00:00Z&end=2027-01-01T00:00:00Z");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dashboard = await response.Content.ReadFromJsonAsync<FinanceDashboardResponse>();
        Assert.NotNull(dashboard);
        Assert.Equal(0m, dashboard.CashInflows);
        Assert.Equal(200m, dashboard.ReceivablesOutstanding);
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
        var login = await response.Content.ReadFromJsonAsync<BarManagement.Api.Contracts.LoginResponse>();
        Assert.NotNull(login);
        return login.AccessToken;
    }

    private void SetBearer(string token)
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
