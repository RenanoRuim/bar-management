namespace BarManagement.Application.Reports;

public interface IFinanceReportService
{
    Task<FinanceDashboardResponse> GetDashboardAsync(
        FinanceDashboardRequest request,
        CancellationToken cancellationToken);
}
