using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BarManagement.Tests;

public sealed class WorkHoursApiTests : IAsyncLifetime
{
    private const string TestPassword = "GoodTest1!";
    private readonly AuthApiFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        await _factory.InitializeDatabaseAsync();
    }

    [Fact]
    public async Task Employee_marks_own_shift_interval_and_isolated_from_other_employee()
    {
        var employeeId = await CreateUserAsync("hours-employee@example.com", RoleNames.Employee);
        await CreateUserAsync("hours-other@example.com", RoleNames.Employee);
        var employeeToken = await LoginAsync("hours-employee@example.com");
        var otherToken = await LoginAsync("hours-other@example.com");

        SetBearer(employeeToken);
        using (var anonymousOpen = await _client.GetAsync(
                   "/api/work-hours/me/open"))
        {
            Assert.True(
                anonymousOpen.StatusCode == HttpStatusCode.OK ||
                anonymousOpen.StatusCode == HttpStatusCode.NoContent);
        }

        var started = DateTime.UtcNow.AddHours(-8);
        using var startResponse = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/start",
            new { operationId = Guid.NewGuid(), atUtc = started });
        Assert.Equal(HttpStatusCode.OK, startResponse.StatusCode);
        var startedShift = await startResponse.Content.ReadFromJsonAsync<WorkShiftResponse>(JsonOptions);
        Assert.NotNull(startedShift);
        Assert.Equal(employeeId, startedShift.EmployeeUserId);

        using var duplicateResponse = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/start",
            new { operationId = Guid.NewGuid(), atUtc = started });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        using var intervalStart = await _client.PostAsJsonAsync(
            "/api/work-hours/me/interval/start",
            new { operationId = Guid.NewGuid(), atUtc = started.AddHours(2) });
        Assert.Equal(HttpStatusCode.OK, intervalStart.StatusCode);

        using var intervalDuplicate = await _client.PostAsJsonAsync(
            "/api/work-hours/me/interval/start",
            new { operationId = Guid.NewGuid(), atUtc = started.AddHours(3) });
        Assert.Equal(HttpStatusCode.Conflict, intervalDuplicate.StatusCode);

        using var intervalEnd = await _client.PostAsJsonAsync(
            "/api/work-hours/me/interval/end",
            new { operationId = Guid.NewGuid(), atUtc = started.AddHours(3) });
        Assert.Equal(HttpStatusCode.OK, intervalEnd.StatusCode);

        using var shiftEnd = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/end",
            new { operationId = Guid.NewGuid(), atUtc = started.AddHours(8) });
        Assert.Equal(HttpStatusCode.OK, shiftEnd.StatusCode);
        var closedShift = await shiftEnd.Content.ReadFromJsonAsync<WorkShiftResponse>(JsonOptions);
        Assert.NotNull(closedShift);
        Assert.Single(closedShift.Intervals);
        Assert.Equal(420, (int)closedShift.NetMinutes);

        SetBearer(otherToken);
        using var otherOpen = await _client.GetAsync("/api/work-hours/me/open");
        Assert.True(
            otherOpen.StatusCode == HttpStatusCode.OK ||
            otherOpen.StatusCode == HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Shift_and_interval_end_retries_are_idempotent_after_closure()
    {
        await CreateUserAsync("hours-idempotent@example.com", RoleNames.Employee);
        await CreateUserAsync("hours-intruder@example.com", RoleNames.Employee);
        var employeeToken = await LoginAsync("hours-idempotent@example.com");
        var intruderToken = await LoginAsync("hours-intruder@example.com");

        SetBearer(employeeToken);
        var started = DateTime.UtcNow.AddHours(-6);
        var shiftStartOpId = Guid.NewGuid();
        var intervalStartOpId = Guid.NewGuid();
        var intervalEndOpId = Guid.NewGuid();
        var shiftEndOpId = Guid.NewGuid();

        using var startShift = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/start",
            new { operationId = shiftStartOpId, atUtc = started });
        Assert.Equal(HttpStatusCode.OK, startShift.StatusCode);

        using var startInterval = await _client.PostAsJsonAsync(
            "/api/work-hours/me/interval/start",
            new { operationId = intervalStartOpId, atUtc = started.AddHours(1) });
        Assert.Equal(HttpStatusCode.OK, startInterval.StatusCode);

        using var endInterval = await _client.PostAsJsonAsync(
            "/api/work-hours/me/interval/end",
            new { operationId = intervalEndOpId, atUtc = started.AddHours(2) });
        Assert.Equal(HttpStatusCode.OK, endInterval.StatusCode);

        // Retry ending interval while shift is still open -> 200 OK (AlreadyApplied)
        using var retryEndIntervalOpen = await _client.PostAsJsonAsync(
            "/api/work-hours/me/interval/end",
            new { operationId = intervalEndOpId, atUtc = started.AddHours(2) });
        Assert.Equal(HttpStatusCode.OK, retryEndIntervalOpen.StatusCode);

        // Close shift
        using var endShift = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/end",
            new { operationId = shiftEndOpId, atUtc = started.AddHours(5) });
        Assert.Equal(HttpStatusCode.OK, endShift.StatusCode);
        var closed = await endShift.Content.ReadFromJsonAsync<WorkShiftResponse>(JsonOptions);
        Assert.NotNull(closed);

        // Retry ending shift AFTER shift is already closed -> must return 200 OK, not 409 NoOpenShift
        using var retryEndShiftClosed = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/end",
            new { operationId = shiftEndOpId, atUtc = started.AddHours(5) });
        Assert.Equal(HttpStatusCode.OK, retryEndShiftClosed.StatusCode);
        var replayedClosed = await retryEndShiftClosed.Content.ReadFromJsonAsync<WorkShiftResponse>(JsonOptions);
        Assert.NotNull(replayedClosed);
        Assert.Equal(closed.Id, replayedClosed.Id);

        // Retry interval start/end AFTER shift is closed -> must also return 200 OK
        using var retryStartIntervalClosed = await _client.PostAsJsonAsync(
            "/api/work-hours/me/interval/start",
            new { operationId = intervalStartOpId, atUtc = started.AddHours(1) });
        Assert.Equal(HttpStatusCode.OK, retryStartIntervalClosed.StatusCode);

        using var retryEndIntervalClosed = await _client.PostAsJsonAsync(
            "/api/work-hours/me/interval/end",
            new { operationId = intervalEndOpId, atUtc = started.AddHours(2) });
        Assert.Equal(HttpStatusCode.OK, retryEndIntervalClosed.StatusCode);

        // Another user trying to reuse shiftEndOpId -> must return 409 Conflict
        SetBearer(intruderToken);
        using var intruderReuse = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/end",
            new { operationId = shiftEndOpId, atUtc = started.AddHours(5) });
        Assert.Equal(HttpStatusCode.Conflict, intruderReuse.StatusCode);
    }

    [Fact]
    public async Task Admin_can_query_team_and_correct_with_audit_but_employee_cannot()
    {
        await CreateUserAsync("hours-admin@example.com", RoleNames.Admin);
        var employeeId = await CreateUserAsync("hours-admin-target@example.com", RoleNames.Employee);
        var adminToken = await LoginAsync("hours-admin@example.com");
        var employeeToken = await LoginAsync("hours-admin-target@example.com");

        SetBearer(employeeToken);
        var started = DateTime.UtcNow.AddHours(-6);
        using var start = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/start",
            new { operationId = Guid.NewGuid(), atUtc = started });
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        var shift = await start.Content.ReadFromJsonAsync<WorkShiftResponse>(JsonOptions);
        Assert.NotNull(shift);

        using var employeeTeam = await _client.GetAsync(
            "/api/work-hours/team");
        Assert.Equal(HttpStatusCode.Forbidden, employeeTeam.StatusCode);

        SetBearer(adminToken);
        var startRange = started.AddDays(-1);
        var endRange = started.AddDays(2);
        using var team = await _client.GetAsync(
            $"/api/work-hours/team?employeeUserId={employeeId}&start={Uri.EscapeDataString(startRange.ToString("O"))}&end={Uri.EscapeDataString(endRange.ToString("O"))}");
        Assert.Equal(HttpStatusCode.OK, team.StatusCode);
        var teamShifts = await team.Content.ReadFromJsonAsync<List<WorkShiftResponse>>(JsonOptions);
        Assert.NotNull(teamShifts);
        Assert.Contains(teamShifts, item => item.Id == shift.Id);

        var operationId = Guid.NewGuid();
        using var correction = await _client.PostAsJsonAsync(
            $"/api/work-hours/shifts/{shift.Id}/corrections",
            new
            {
                operationId,
                startedAtUtc = started.AddMinutes(10),
                endedAtUtc = started.AddHours(4).AddMinutes(10),
                reason = "Esquecimento de inicio e fim"
            });
        Assert.Equal(HttpStatusCode.OK, correction.StatusCode);
        var corrected = await correction.Content.ReadFromJsonAsync<WorkShiftResponse>(JsonOptions);
        Assert.NotNull(corrected);
        Assert.Equal(BarManagement.Domain.WorkHours.WorkShiftStatus.Corrigido, corrected.Status);
        Assert.Equal(240, (int)corrected.GrossMinutes);
        Assert.Equal(240, (int)corrected.NetMinutes);
        Assert.Equal("hours-admin-target@example.com", corrected.EmployeeEmail);
        Assert.Single(corrected.Corrections);
        Assert.Equal("Esquecimento de inicio e fim", corrected.Corrections[0].Reason);

        using var correctionReplay = await _client.PostAsJsonAsync(
            $"/api/work-hours/shifts/{shift.Id}/corrections",
            new
            {
                operationId,
                startedAtUtc = started.AddMinutes(10),
                endedAtUtc = started.AddHours(4).AddMinutes(10),
                reason = "Esquecimento de inicio e fim"
            });
        Assert.Equal(HttpStatusCode.OK, correctionReplay.StatusCode);
        var replayedCorrected = await correctionReplay.Content.ReadFromJsonAsync<WorkShiftResponse>(JsonOptions);
        Assert.NotNull(replayedCorrected);
        Assert.Equal(corrected.Id, replayedCorrected.Id);
        Assert.Equal(BarManagement.Domain.WorkHours.WorkShiftStatus.Corrigido, replayedCorrected.Status);
        Assert.Equal(corrected.GrossMinutes, replayedCorrected.GrossMinutes);
        Assert.Equal(corrected.BreakMinutes, replayedCorrected.BreakMinutes);
        Assert.Equal(corrected.NetMinutes, replayedCorrected.NetMinutes);
        Assert.Equal("hours-admin-target@example.com", replayedCorrected.EmployeeEmail);
        Assert.Single(replayedCorrected.Corrections);
        Assert.Equal(corrected.Corrections[0].Id, replayedCorrected.Corrections[0].Id);

        // Reusing correction operationId on another shift returns 409 Conflict
        SetBearer(employeeToken);
        using var secondStart = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/start",
            new { operationId = Guid.NewGuid(), atUtc = started.AddHours(5) });
        Assert.Equal(HttpStatusCode.OK, secondStart.StatusCode);
        var secondShift = await secondStart.Content.ReadFromJsonAsync<WorkShiftResponse>(JsonOptions);
        Assert.NotNull(secondShift);

        SetBearer(adminToken);
        using var conflictCorrection = await _client.PostAsJsonAsync(
            $"/api/work-hours/shifts/{secondShift.Id}/corrections",
            new
            {
                operationId,
                startedAtUtc = started.AddHours(5).AddMinutes(5),
                reason = "Reuso de operationId em outro turno"
            });
        Assert.Equal(HttpStatusCode.Conflict, conflictCorrection.StatusCode);
    }

    [Fact]
    public async Task Without_token_returns_401_and_invalid_range_returns_400()
    {
        using var response = await _client.GetAsync("/api/work-hours/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        await CreateUserAsync("hours-range-admin@example.com", RoleNames.Admin);
        var token = await LoginAsync("hours-range-admin@example.com");
        SetBearer(token);
        using var invalidRange = await _client.GetAsync(
            "/api/work-hours/team?start=2026-12-31T00:00:00Z&end=2026-12-01T00:00:00Z");
        Assert.Equal(HttpStatusCode.BadRequest, invalidRange.StatusCode);

        using var tooLongRange = await _client.GetAsync(
            "/api/work-hours/team?start=2025-01-01T00:00:00Z&end=2026-12-31T00:00:00Z");
        Assert.Equal(HttpStatusCode.BadRequest, tooLongRange.StatusCode);

        using var futureMark = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/start",
            new { operationId = Guid.NewGuid(), atUtc = DateTime.UtcNow.AddHours(1) });
        Assert.Equal(HttpStatusCode.Conflict, futureMark.StatusCode);

        using var ancientMark = await _client.PostAsJsonAsync(
            "/api/work-hours/me/shift/start",
            new { operationId = Guid.NewGuid(), atUtc = DateTime.UtcNow.AddDays(-60) });
        Assert.Equal(HttpStatusCode.Conflict, ancientMark.StatusCode);
    }

    private async Task<Guid> CreateUserAsync(string email, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roleManager.RoleExistsAsync(role))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>(role));
            Assert.True(roleResult.Succeeded);
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Email = email, UserName = email };
        var createResult = await userManager.CreateAsync(user, TestPassword);
        Assert.True(createResult.Succeeded);
        await userManager.AddToRoleAsync(user, role);
        return user.Id;
    }

    private async Task<string> LoginAsync(string email)
    {
        using var response = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = TestPassword });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        Assert.NotNull(login);
        return login.AccessToken;
    }

    private void SetBearer(string token)
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    private static JsonSerializerOptions JsonOptions { get; } =
        new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
