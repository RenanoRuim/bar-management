using BarManagement.Application.Demo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/demo")]
public sealed class DemoController : ControllerBase
{
    private readonly IDemoGreetingService _greetingService;

    public DemoController(IDemoGreetingService greetingService)
    {
        _greetingService = greetingService;
    }

    [HttpGet("greeting")]
    [ProducesResponseType<DemoGreetingResponse>(StatusCodes.Status200OK)]
    public ActionResult<DemoGreetingResponse> GetGreeting()
    {
        return Ok(_greetingService.GetGreeting());
    }
}
