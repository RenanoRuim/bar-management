using System.IdentityModel.Tokens.Jwt;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BarManagement.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly JwtTokenService _tokenService;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        JwtTokenService tokenService)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _tokenService = tokenService;
    }

    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(
        LoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email!);
        if (user is null || await _userManager.IsLockedOutAsync(user))
        {
            return Unauthorized();
        }

        var signInResult = await _signInManager.CheckPasswordSignInAsync(
            user,
            request.Password!,
            lockoutOnFailure: true);
        if (!signInResult.Succeeded)
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(user.SecurityStamp))
        {
            await _userManager.UpdateSecurityStampAsync(user);
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToArray();
        var (token, expiresAtUtc) = _tokenService.CreateToken(user, roles);

        return Ok(new LoginResponse(
            token,
            expiresAtUtc,
            new AuthenticatedUserResponse(user.Id, user.Email!, roles)));
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<AuthenticatedUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthenticatedUserResponse>> GetIdentity()
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (!Guid.TryParse(subject, out var userId))
        {
            return Unauthorized();
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || await _userManager.IsLockedOutAsync(user))
        {
            return Unauthorized();
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToArray();

        return Ok(new AuthenticatedUserResponse(user.Id, user.Email!, roles));
    }
}
