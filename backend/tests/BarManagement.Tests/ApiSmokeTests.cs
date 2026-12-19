using System.Net;
using System.Net.Http.Headers;
using System.Text;
using BarManagement.Api.Security;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BarManagement.Tests;

public sealed class ApiSmokeTests : IAsyncLifetime
{
    private readonly AuthApiFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        await _factory.InitializeDatabaseAsync();
    }

    [Fact]
    public async Task Health_endpoint_returns_healthy()
    {
        using var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Liveness_endpoint_returns_healthy_without_database_check()
    {
        await using var offlineDbFactory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] =
                            "Host=127.0.0.1;Port=1;Database=offline_test;Username=test;Password=test;Timeout=1",
                        ["Authentication:Jwt:SigningKey"] =
                            AuthApiFactory.SigningKey
                    });
                });
            });
        using var offlineClient = offlineDbFactory.CreateClient();

        using var response = await offlineClient.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Demo_endpoint_returns_application_service_response()
    {
        await SetAuthorizationAsync("Funcionário");
        using var response = await _client.GetAsync("/api/demo/greeting");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("A API está pronta para começar.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_product_rejects_missing_required_fields()
    {
        await SetAuthorizationAsync("Admin");
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await _client.PostAsync("/api/products", content);

        Assert.True(
            response.StatusCode == HttpStatusCode.BadRequest,
            $"Expected 400 Bad Request but received {(int)response.StatusCode}: " +
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_product_rejects_unknown_type()
    {
        await SetAuthorizationAsync("Admin");
        const string product = """
            {
              "name": "Suco",
              "quantity": 1,
              "salePrice": 7.50,
              "type": "CategoriaInexistente"
            }
            """;
        using var content = new StringContent(product, Encoding.UTF8, "application/json");

        using var response = await _client.PostAsync("/api/products", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Withdraw_stock_rejects_an_empty_operation_id()
    {
        await SetAuthorizationAsync("Funcionário");
        const string requestBody = """
            {
              "operationId": "00000000-0000-0000-0000-000000000000",
              "quantity": 1
            }
            """;
        using var content = new StringContent(requestBody, Encoding.UTF8, "application/json");

        using var response = await _client.PostAsync(
            $"/api/products/{Guid.NewGuid()}/withdrawals",
            content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Product_endpoints_require_authentication()
    {
        using var response = await _client.GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task SetAuthorizationAsync(string role)
    {
        using var scope = _factory.Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole<Guid>(role));
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"smoke-{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser
        {
            Email = email,
            UserName = email
        };
        var createResult = await userManager.CreateAsync(user, "SmokeTest1!");
        Assert.True(createResult.Succeeded);
        await userManager.AddToRoleAsync(user, role);

        var token = _factory.Services
            .GetRequiredService<JwtTokenService>()
            .CreateToken(user, [role])
            .Token;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token);
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }
}
