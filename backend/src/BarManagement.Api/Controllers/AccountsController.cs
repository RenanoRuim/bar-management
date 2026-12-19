using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BarManagement.Api.Controllers;

[ApiController]
[Authorize(Roles = RoleNames.Admin)]
[Route("api/accounts")]
public sealed class AccountsController : ControllerBase
{
    private static readonly DateTimeOffset PermanentDeactivationThreshold =
        new(9998, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly ILogger<AccountsController> _logger;

    public AccountsController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        ILogger<AccountsController> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _logger = logger;
    }

    [HttpGet("employees")]
    [ProducesResponseType<IReadOnlyList<EmployeeAccountResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmployeeAccountResponse>>> GetEmployees()
    {
        var employees = await _userManager.GetUsersInRoleAsync(RoleNames.Employee);
        var admins = (await _userManager.GetUsersInRoleAsync(RoleNames.Admin))
            .Select(admin => admin.Id)
            .ToHashSet();

        var now = DateTimeOffset.UtcNow;
        var responses = employees
            .Where(user => !admins.Contains(user.Id))
            .OrderBy(user => user.Email, StringComparer.OrdinalIgnoreCase)
            .Select(user => ToEmployeeResponse(user, now))
            .ToList();

        return Ok(responses);
    }

    [HttpPost("employees")]
    [ProducesResponseType<AuthenticatedUserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthenticatedUserResponse>> CreateEmployee(
        CreateEmployeeRequest request)
    {
        var employeeRole = await _roleManager.FindByNameAsync(RoleNames.Employee);
        if (employeeRole is null)
        {
            var roleResult = await _roleManager.CreateAsync(
                new IdentityRole<Guid>(RoleNames.Employee));
            if (!roleResult.Succeeded)
            {
                _logger.LogError(
                    "Could not ensure employee role: {Errors}",
                    string.Join("; ", roleResult.Errors.Select(error => error.Description)));
                return Problem("Não foi possível preparar o papel de funcionário.");
            }
        }

        var user = new ApplicationUser
        {
            Email = request.Email,
            UserName = request.Email
        };
        var createResult = await _userManager.CreateAsync(user, request.Password!);
        if (!createResult.Succeeded)
        {
            return IdentityValidationProblem<AuthenticatedUserResponse>(createResult);
        }

        var addRoleResult = await _userManager.AddToRoleAsync(user, RoleNames.Employee);
        if (!addRoleResult.Succeeded)
        {
            var cleanupResult = await _userManager.DeleteAsync(user);
            _logger.LogError(
                "Could not assign employee role. Cleanup succeeded: {CleanupSucceeded}. Errors: {Errors}",
                cleanupResult.Succeeded,
                string.Join("; ", addRoleResult.Errors.Select(error => error.Description)));
            return Problem("Não foi possível concluir a criação da conta.");
        }

        var response = new AuthenticatedUserResponse(
            user.Id,
            user.Email!,
            [RoleNames.Employee]);

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("employees/{id:guid}/deactivate")]
    [ProducesResponseType<EmployeeAccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeAccountResponse>> DeactivateEmployee(Guid id)
    {
        var (user, errorResult) = await FindTargetEmployeeAsync(id);
        if (errorResult is not null)
        {
            return errorResult;
        }

        await _userManager.SetLockoutEnabledAsync(user!, true);
        var lockResult = await _userManager.SetLockoutEndDateAsync(
            user!,
            DateTimeOffset.MaxValue);
        if (!lockResult.Succeeded)
        {
            return Problem("Não foi possível inativar a conta do funcionário.");
        }

        await _userManager.UpdateSecurityStampAsync(user!);
        return Ok(ToEmployeeResponse(user!, DateTimeOffset.UtcNow));
    }

    [HttpPost("employees/{id:guid}/reactivate")]
    [ProducesResponseType<EmployeeAccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeAccountResponse>> ReactivateEmployee(Guid id)
    {
        var (user, errorResult) = await FindTargetEmployeeAsync(id);
        if (errorResult is not null)
        {
            return errorResult;
        }

        var unlockResult = await _userManager.SetLockoutEndDateAsync(user!, null);
        if (!unlockResult.Succeeded)
        {
            return Problem("Não foi possível reativar a conta do funcionário.");
        }

        await _userManager.ResetAccessFailedCountAsync(user!);
        await _userManager.UpdateSecurityStampAsync(user!);
        return Ok(ToEmployeeResponse(user!, DateTimeOffset.UtcNow));
    }

    [HttpPost("employees/{id:guid}/reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ResetEmployeePassword(
        Guid id,
        ResetEmployeePasswordRequest request)
    {
        var (user, errorResult) = await FindTargetEmployeeAsync(id);
        if (errorResult is not null)
        {
            return errorResult.Result!;
        }

        var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user!);
        var resetResult = await _userManager.ResetPasswordAsync(
            user!,
            resetToken,
            request.NewPassword!);
        if (!resetResult.Succeeded)
        {
            return ValidationProblem(BuildValidationProblemDetails(resetResult));
        }

        await _userManager.ResetAccessFailedCountAsync(user!);
        await _userManager.UpdateSecurityStampAsync(user!);
        return NoContent();
    }

    private async Task<(ApplicationUser? User, ActionResult<EmployeeAccountResponse>? Error)> FindTargetEmployeeAsync(
        Guid id)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return (null, NotFound());
        }

        var roles = await _userManager.GetRolesAsync(user);
        if (roles.Contains(RoleNames.Admin))
        {
            return (null, Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Operação não permitida",
                Detail = "Contas Admin não podem ser alteradas por este endpoint."
            }));
        }

        if (!roles.Contains(RoleNames.Employee))
        {
            return (null, NotFound());
        }

        return (user, null);
    }

    private static EmployeeAccountResponse ToEmployeeResponse(
        ApplicationUser user,
        DateTimeOffset nowUtc)
    {
        var lockoutEnd = user.LockoutEnd;
        var isLockedOut = user.LockoutEnabled &&
                          lockoutEnd.HasValue &&
                          lockoutEnd.Value > nowUtc;
        var isPermanentlyDeactivated = isLockedOut &&
                                       lockoutEnd!.Value >= PermanentDeactivationThreshold;

        return new EmployeeAccountResponse(
            user.Id,
            user.Email ?? user.UserName ?? string.Empty,
            IsActive: !isPermanentlyDeactivated,
            IsLockedOut: isLockedOut,
            LockoutEndUtc: isLockedOut ? lockoutEnd : null,
            Roles: [RoleNames.Employee]);
    }

    private ActionResult<T> IdentityValidationProblem<T>(IdentityResult result)
    {
        return ValidationProblem(BuildValidationProblemDetails(result));
    }

    private static ValidationProblemDetails BuildValidationProblemDetails(IdentityResult result)
    {
        var errors = result.Errors
            .GroupBy(error => error.Code)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.Description).ToArray());

        return new ValidationProblemDetails(errors);
    }
}
