namespace BarManagement.Api.Contracts;

public sealed record AuthenticatedUserResponse(
    Guid Id,
    string Email,
    IReadOnlyList<string> Roles);
