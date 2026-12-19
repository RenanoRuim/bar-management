using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Application.WorkHours;
using BarManagement.Domain.WorkHours;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BarManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/work-hours")]
public sealed class WorkHoursController : ControllerBase
{
    private readonly IWorkHoursService _workHours;
    private readonly UserManager<ApplicationUser> _userManager;

    public WorkHoursController(
        IWorkHoursService workHours,
        UserManager<ApplicationUser> userManager)
    {
        _workHours = workHours;
        _userManager = userManager;
    }

    [HttpGet("me/open")]
    public async Task<ActionResult<WorkShiftResponse?>> GetOpen(
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var shift = await _workHours.GetOpenShiftAsync(
            userId.Value,
            cancellationToken);
        return Ok(shift is null ? null : ToResponse(shift, GetAuthenticatedUserEmail()));
    }

    [HttpPost("me/shift/start")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<IActionResult> StartShift(
        WorkHoursMarkRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _workHours.StartShiftAsync(
            userId.Value,
            request.OperationId!.Value,
            request.AtUtc ?? DateTime.UtcNow,
            cancellationToken);
        return await ToOperationResultAsync(result, GetAuthenticatedUserEmail(), cancellationToken);
    }

    [HttpPost("me/shift/end")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<IActionResult> EndShift(
        WorkHoursMarkRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _workHours.EndShiftAsync(
            userId.Value,
            request.OperationId!.Value,
            request.AtUtc ?? DateTime.UtcNow,
            cancellationToken);
        return await ToOperationResultAsync(result, GetAuthenticatedUserEmail(), cancellationToken);
    }

    [HttpPost("me/interval/start")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<IActionResult> StartInterval(
        WorkHoursMarkRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _workHours.StartIntervalAsync(
            userId.Value,
            request.OperationId!.Value,
            request.AtUtc ?? DateTime.UtcNow,
            cancellationToken);
        return await ToOperationResultAsync(result, GetAuthenticatedUserEmail(), cancellationToken);
    }

    [HttpPost("me/interval/end")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<IActionResult> EndInterval(
        WorkHoursMarkRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _workHours.EndIntervalAsync(
            userId.Value,
            request.OperationId!.Value,
            request.AtUtc ?? DateTime.UtcNow,
            cancellationToken);
        return await ToOperationResultAsync(result, GetAuthenticatedUserEmail(), cancellationToken);
    }

    [HttpGet("me")]
    public async Task<ActionResult<IReadOnlyList<WorkShiftResponse>>> GetMy(
        [FromQuery] DateTimeOffset? start,
        [FromQuery] DateTimeOffset? end,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        if (!TryParseRange(start, end, out var startUtc, out var endUtc))
        {
            return BadRequest("Informe start/end validos em UTC.");
        }

        var shifts = await _workHours.GetMyShiftsAsync(
            userId.Value,
            startUtc,
            endUtc,
            cancellationToken);
        var email = GetAuthenticatedUserEmail();
        return Ok(shifts.Select(shift => ToResponse(shift, email)).ToList());
    }

    [HttpGet("team")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<IReadOnlyList<WorkShiftResponse>>> GetTeam(
        [FromQuery] Guid? employeeUserId,
        [FromQuery] DateTimeOffset? start,
        [FromQuery] DateTimeOffset? end,
        CancellationToken cancellationToken)
    {
        if (!TryParseRange(start, end, out var startUtc, out var endUtc))
        {
            return BadRequest("Informe start/end validos em UTC.");
        }

        var shifts = await _workHours.GetTeamShiftsAsync(
            employeeUserId,
            startUtc,
            endUtc,
            cancellationToken);
        var emailsByUserId = await ResolveUserEmailsAsync(
            shifts.Select(shift => shift.EmployeeUserId).Distinct().ToArray(),
            cancellationToken);
        return Ok(shifts
            .Select(shift => ToResponse(
                shift,
                emailsByUserId.GetValueOrDefault(shift.EmployeeUserId)))
            .ToList());
    }

    [HttpPost("shifts/{shiftId:guid}/corrections")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> Correct(
        Guid shiftId,
        CorrectWorkShiftRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _workHours.CorrectShiftAsync(
            shiftId,
            request.IntervalId,
            request.StartedAtUtc?.ToUniversalTime(),
            request.EndedAtUtc?.ToUniversalTime(),
            request.Reason!,
            userId.Value,
            request.OperationId!.Value,
            cancellationToken);
        return await ToOperationResultAsync(result, knownEmail: null, cancellationToken);
    }

    private async Task<IActionResult> ToOperationResultAsync(
        WorkHoursOperationResult result,
        string? knownEmail,
        CancellationToken cancellationToken)
    {
        if (result.Status is WorkHoursOperationStatus.Success or
            WorkHoursOperationStatus.AlreadyApplied)
        {
            if (result.Shift is null)
            {
                return Ok();
            }

            var email = knownEmail;
            if (email is null)
            {
                var emails = await ResolveUserEmailsAsync(
                    [result.Shift.EmployeeUserId],
                    cancellationToken);
                email = emails.GetValueOrDefault(result.Shift.EmployeeUserId);
            }

            return Ok(ToResponse(result.Shift, email));
        }

        if (result.Status == WorkHoursOperationStatus.NotFound)
        {
            return NotFound();
        }

        if (result.Status == WorkHoursOperationStatus.NoOpenShift)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Nenhum turno aberto"
            });
        }

        var title = result.Status switch
        {
            WorkHoursOperationStatus.ShiftOpen => "Turno ja aberto",
            WorkHoursOperationStatus.IntervalOpen => "Intervalo ja aberto",
            WorkHoursOperationStatus.InvalidTime => "Horario invalido",
            WorkHoursOperationStatus.Conflict => "Operacao conflitante",
            _ => "Nao foi possivel concluir a operacao"
        };
        return Conflict(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = title
        });
    }

    private async Task<Dictionary<Guid, string?>> ResolveUserEmailsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        return await _userManager.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new { user.Id, Email = user.Email ?? user.UserName })
            .ToDictionaryAsync(item => item.Id, item => item.Email, cancellationToken);
    }

    private Guid? GetAuthenticatedUserId()
    {
        return Guid.TryParse(
            User.FindFirstValue(JwtRegisteredClaimNames.Sub),
            out var userId)
            ? userId
            : null;
    }

    private string? GetAuthenticatedUserEmail()
    {
        return User.FindFirstValue(JwtRegisteredClaimNames.Email);
    }

    private static bool TryParseRange(
        DateTimeOffset? start,
        DateTimeOffset? end,
        out DateTime startUtc,
        out DateTime endUtc)
    {
        if (start is null || end is null)
        {
            startUtc = default;
            endUtc = default;
            return false;
        }

        startUtc = start.Value.UtcDateTime;
        endUtc = end.Value.UtcDateTime;
        if (endUtc <= startUtc ||
            endUtc - startUtc > TimeSpan.FromDays(366))
        {
            return false;
        }

        return true;
    }

    private static WorkShiftResponse ToResponse(WorkShift shift, string? employeeEmail)
    {
        var gross = shift.EndedAtUtc is null
            ? TimeSpan.Zero
            : shift.EndedAtUtc.Value - shift.StartedAtUtc;
        var breaks = shift.Intervals
            .Where(interval => interval.EndedAtUtc is not null)
            .Aggregate(
                TimeSpan.Zero,
                (total, interval) => total + interval.Duration);

        return new WorkShiftResponse(
            shift.Id,
            shift.EmployeeUserId,
            shift.OperationId,
            shift.StartedAtUtc,
            shift.EndedAtUtc,
            shift.EndOperationId,
            shift.Status,
            gross.TotalMinutes,
            breaks.TotalMinutes,
            shift.NetDuration.TotalMinutes,
            shift.Intervals
                .OrderBy(interval => interval.StartedAtUtc)
                .Select(interval => new WorkIntervalResponse(
                    interval.Id,
                    interval.OperationId,
                    interval.StartedAtUtc,
                    interval.EndedAtUtc,
                    interval.EndOperationId,
                    interval.Duration.TotalMinutes))
                .ToList(),
            shift.Corrections
                .OrderBy(correction => correction.CreatedAtUtc)
                .Select(correction =>
                    new WorkShiftCorrectionResponse(
                        correction.Id,
                        correction.IntervalId,
                        correction.FieldName,
                        correction.PreviousValue,
                        correction.NewValue,
                        correction.CorrectedByUserId,
                        correction.Reason,
                        correction.OperationId,
                        correction.CreatedAtUtc))
                .ToList(),
            employeeEmail);
    }
}
