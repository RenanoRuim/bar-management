using BarManagement.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BarManagement.Api.HealthChecks;

public sealed class DatabaseReadinessHealthCheck
    : IHealthCheck
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DatabaseReadinessHealthCheck> _logger;

    public DatabaseReadinessHealthCheck(
        IServiceScopeFactory scopeFactory,
        ILogger<DatabaseReadinessHealthCheck> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider
                .GetRequiredService<BarManagementDbContext>();
            var canConnect = await dbContext.Database
                .CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("Database available")
                : HealthCheckResult.Unhealthy("Database unavailable");
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Database readiness check failed");
            return HealthCheckResult.Unhealthy(
                "Database unavailable");
        }
    }
}
