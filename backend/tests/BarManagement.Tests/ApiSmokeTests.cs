using System.Net;
using System.Net.Http.Headers;
using System.Text;
using BarManagement.Api.Security;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BarManagement.Tests;

public sealed class ApiSmokeTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public ApiSmokeTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        "Host=localhost;Database=bar_management_tests;Username=test;Password=test",
                    ["Authentication:Jwt:SigningKey"] =
                        "TestOnlySigningKey-NotForProduction-123456"
                });
            });
        });
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Health_endpoint_returns_healthy()
    {
        using var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Demo_endpoint_returns_application_service_response()
    {
        SetAuthorization("Funcionário");
        using var response = await _client.GetAsync("/api/demo/greeting");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("A API está pronta para começar.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_product_rejects_missing_required_fields()
    {
        SetAuthorization("Admin");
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
        SetAuthorization("Admin");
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
        SetAuthorization("Funcionário");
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

    private void SetAuthorization(string role)
    {
        var token = _factory.Services.GetRequiredService<JwtTokenService>().CreateToken(
        new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = "test@example.com",
            UserName = "test@example.com"
        },
        [role]).Token;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
        token);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
