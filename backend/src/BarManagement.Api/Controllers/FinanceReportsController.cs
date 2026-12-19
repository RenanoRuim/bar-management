using BarManagement.Api.Security;
using BarManagement.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarManagement.Api.Controllers;

[ApiController]
[Authorize(Roles = RoleNames.Admin)]
[Route("api/reports/finance")]
public sealed class FinanceReportsController : ControllerBase
{
    private readonly IFinanceReportService _reports;

    public FinanceReportsController(IFinanceReportService reports)
    {
        _reports = reports;
    }

    [HttpGet("dashboard")]
    [ProducesResponseType<FinanceDashboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<FinanceDashboardResponse>> GetDashboard(
        [FromQuery] DateTimeOffset? start,
        [FromQuery] DateTimeOffset? end,
        CancellationToken cancellationToken)
    {
        if (start is null || end is null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Periodo obrigatorio",
                Detail = "Informe start e end em formato ISO 8601."
            });
        }

        var startUtc = start.Value.UtcDateTime;
        var endUtc = end.Value.UtcDateTime;
        if (endUtc <= startUtc)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Periodo invalido",
                Detail = "A data final deve ser posterior a data inicial."
            });
        }

        if (endUtc - startUtc > TimeSpan.FromDays(366))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Periodo excede o limite",
                Detail = "O intervalo maximo e de 366 dias."
            });
        }

        try
        {
            var response = await _reports.GetDashboardAsync(
                new FinanceDashboardRequest(startUtc, endUtc),
                cancellationToken);
            return Ok(response);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Periodo invalido",
                Detail = exception.Message
            });
        }
    }
}
