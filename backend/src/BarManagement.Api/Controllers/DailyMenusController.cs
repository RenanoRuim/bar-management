using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Application.Orders;
using BarManagement.Domain.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/daily-menus")]
public sealed class DailyMenusController : ControllerBase
{
    private readonly IDailyMenuService _menus;

    public DailyMenusController(IDailyMenuService menus)
    {
        _menus = menus;
    }

    [HttpGet("today")]
    public async Task<ActionResult<DailyMenuResponse>> GetToday(
        CancellationToken cancellationToken)
    {
        var today = GetSaoPauloDate(DateTime.UtcNow);
        var menu = await _menus.GetAsync(today, cancellationToken);
        return menu is null
            ? NotFound()
            : Ok(ToResponse(menu));
    }

    [HttpGet("{date}")]
    public async Task<ActionResult<DailyMenuResponse>> GetByDate(
        string date,
        CancellationToken cancellationToken)
    {
        if (!DateOnly.TryParseExact(
                date,
                "yyyy-MM-dd",
                null,
                System.Globalization.DateTimeStyles.None,
                out var menuDate))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Data invalida",
                Detail = "Use o formato yyyy-MM-dd."
            });
        }

        var menu = await _menus.GetAsync(menuDate, cancellationToken);
        return menu is null
            ? NotFound()
            : Ok(ToResponse(menu));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DailyMenuResponse>>> GetRecent(
        [FromQuery] int take = 30,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var menus = await _menus.GetRecentAsync(take, cancellationToken);
            return Ok(menus.Select(ToResponse).ToList());
        }
        catch (ArgumentOutOfRangeException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Limite invalido",
                Detail = exception.Message
            });
        }
    }

    [HttpPut("{date}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> SaveDraft(
        string date,
        SaveDailyMenuRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseDate(date, out var menuDate))
        {
            return BadRequest("Use o formato yyyy-MM-dd.");
        }

        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var writes = request.Items!.Select(item => new DailyMenuItemWrite(
            item.DishId!.Value,
            item.DisplayOrder,
            item.IsAvailable,
            item.Price)).ToList();

        var result = await _menus.SaveDraftAsync(
            menuDate,
            writes,
            userId.Value,
            cancellationToken);
        return ToOperationResult(result);
    }

    [HttpPost("{date}/publish")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> Publish(
        string date,
        CancellationToken cancellationToken)
    {
        if (!TryParseDate(date, out var menuDate))
        {
            return BadRequest("Use o formato yyyy-MM-dd.");
        }

        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _menus.PublishAsync(
            menuDate,
            userId.Value,
            cancellationToken);
        return ToOperationResult(result);
    }

    [HttpPost("copy")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> Copy(
        CopyDailyMenuRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseDate(request.SourceDate!, out var sourceDate) ||
            !TryParseDate(request.TargetDate!, out var targetDate))
        {
            return BadRequest("Use o formato yyyy-MM-dd.");
        }

        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _menus.CopyAsync(
            sourceDate,
            targetDate,
            userId.Value,
            cancellationToken);
        return ToOperationResult(result);
    }

    [HttpPut("{date}/items/{dishId:guid}/availability")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<IActionResult> SetAvailability(
        string date,
        Guid dishId,
        SetDailyMenuAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseDate(date, out var menuDate))
        {
            return BadRequest("Use o formato yyyy-MM-dd.");
        }

        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _menus.SetItemAvailabilityAsync(
            menuDate,
            dishId,
            request.IsAvailable!.Value,
            userId.Value,
            cancellationToken);
        return ToOperationResult(result);
    }

    private IActionResult ToOperationResult(
        DailyMenuOperationResult result)
    {
        if (result.Status == DailyMenuOperationStatus.Success)
        {
            return result.Menu is null
                ? NoContent()
                : Ok(ToResponse(result.Menu));
        }

        if (result.Status == DailyMenuOperationStatus.NotFound)
        {
            return NotFound();
        }

        if (result.Status == DailyMenuOperationStatus.AlreadyPublished)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Cardapio publicado",
                Detail = "Cardapios publicados nao podem ser editados diretamente."
            });
        }

        if (result.Status == DailyMenuOperationStatus.NoItems)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Cardapio vazio",
                Detail = "Adicione pelo menos um prato antes da publicacao."
            });
        }

        var title = result.Status switch
        {
            DailyMenuOperationStatus.InvalidDish => "Prato invalido",
            _ => "Operacao conflitante"
        };
        return Conflict(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = title
        });
    }

    private Guid? GetAuthenticatedUserId()
    {
        return Guid.TryParse(
            User.FindFirstValue(JwtRegisteredClaimNames.Sub),
            out var userId)
            ? userId
            : null;
    }

    private static bool TryParseDate(string date, out DateOnly menuDate)
    {
        return DateOnly.TryParseExact(
            date,
            "yyyy-MM-dd",
            null,
            System.Globalization.DateTimeStyles.None,
            out menuDate);
    }

    private static DailyMenuResponse ToResponse(DailyMenu menu)
    {
        return new DailyMenuResponse(
            menu.Id,
            menu.MenuDate,
            menu.Status,
            menu.CreatedAtUtc,
            menu.CreatedByUserId,
            menu.PublishedAtUtc,
            menu.PublishedByUserId,
            menu.Items
                .OrderBy(item => item.DisplayOrder)
                .ThenBy(item => item.DishName)
                .Select(item => new DailyMenuItemResponse(
                    item.Id,
                    item.DishId,
                    item.DishName,
                    item.Price,
                    item.DisplayOrder,
                    item.IsAvailable))
                .ToList());
    }

    private static DateOnly GetSaoPauloDate(DateTime utcNow)
    {
        TimeZoneInfo timezone;
        try
        {
            timezone = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        }
        catch (TimeZoneNotFoundException)
        {
            timezone = TimeZoneInfo.FindSystemTimeZoneById(
                "E. South America Standard Time");
        }

        return DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(utcNow, timezone));
    }
}
