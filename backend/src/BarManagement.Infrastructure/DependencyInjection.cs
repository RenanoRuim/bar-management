using BarManagement.Infrastructure.Persistence;
using BarManagement.Application.Products;
using BarManagement.Application.Orders;
using BarManagement.Application.Finance;
using BarManagement.Application.Reports;
using BarManagement.Application.WorkHours;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BarManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IDailyMenuRepository, DailyMenuRepository>();
        services.AddScoped<IFinanceRepository, FinanceRepository>();
        services.AddScoped<IFinanceReportRepository, FinanceReportRepository>();
        services.AddScoped<IWorkHoursRepository, WorkHoursRepository>();

        services.AddDbContext<BarManagementDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' is not configured. " +
                    "Set it with .NET User Secrets or an environment variable.");
            }

            options.UseNpgsql(connectionString);
        });

        return services;
    }
}
