namespace BarManagement.Application.Reports;

public sealed class FinanceReportService : IFinanceReportService
{
    private readonly IFinanceReportRepository _repository;

    public FinanceReportService(IFinanceReportRepository repository)
    {
        _repository = repository;
    }

    public Task<FinanceDashboardResponse> GetDashboardAsync(
        FinanceDashboardRequest request,
        CancellationToken cancellationToken)
    {
        if (request.StartUtc.Kind == DateTimeKind.Unspecified ||
            request.EndUtc.Kind == DateTimeKind.Unspecified)
        {
            throw new ArgumentException("As datas do relatório devem incluir timezone UTC.");
        }

        var start = request.StartUtc.ToUniversalTime();
        var end = request.EndUtc.ToUniversalTime();
        if (end <= start)
        {
            throw new ArgumentException("A data final deve ser posterior a inicial.");
        }

        if (end - start > TimeSpan.FromDays(366))
        {
            throw new ArgumentException("O intervalo do relatório nao pode exceder 366 dias.");
        }

        return _repository.GetDashboardAsync(
            new FinanceDashboardRequest(start, end),
            cancellationToken);
    }
}
