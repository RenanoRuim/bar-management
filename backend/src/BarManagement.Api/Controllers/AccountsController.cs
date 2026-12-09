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
            return IdentityValidationProblem(createResult);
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

    private ActionResult<AuthenticatedUserResponse> IdentityValidationProblem(
        IdentityResult result)
    {
        var errors = result.Errors
            .GroupBy(error => error.Code)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.Description).ToArray());

        return ValidationProblem(new ValidationProblemDetails(errors));
    }
}
