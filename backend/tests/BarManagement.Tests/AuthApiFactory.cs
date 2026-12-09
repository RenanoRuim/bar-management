using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Data.Sqlite;

namespace BarManagement.Tests;

public sealed class AuthApiFactory : WebApplicationFactory<Program>
{
    public const string SigningKey = "IntegrationTestSigningKey-NotForProduction-123456";

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"bar-management-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_databasePath};Default Timeout=10;Pooling=False",
                ["Authentication:Jwt:SigningKey"] = SigningKey
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<BarManagementDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<BarManagementDbContext>>();
            services.RemoveAll<BarManagementDbContext>();
            services.AddDbContext<BarManagementDbContext>(
                options => options.UseSqlite(
                    $"Data Source={_databasePath};Default Timeout=10;Pooling=False"));
        });
    }

    public async Task InitializeDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(_databasePath))
        {
            SqliteConnection.ClearAllPools();
            File.Delete(_databasePath);
        }
    }
}
