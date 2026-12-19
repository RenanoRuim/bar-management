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
    private readonly IHostEnvironment _environment;

    public DemoController(
        IDemoGreetingService greetingService,
        IHostEnvironment environment)
    {
        _greetingService = greetingService;
        _environment = environment;
    }

    [HttpGet("greeting")]
    [ProducesResponseType<DemoGreetingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<DemoGreetingResponse> GetGreeting()
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        return Ok(_greetingService.GetGreeting());
    }
}
