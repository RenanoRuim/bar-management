namespace BarManagement.Application.Reports;

public interface IFinanceReportRepository
{
    Task<FinanceDashboardResponse> GetDashboardAsync(
        FinanceDashboardRequest request,
        CancellationToken cancellationToken);
}
