using System.ComponentModel.DataAnnotations;

namespace BarManagement.Api.Contracts;

public sealed class CreateEmployeeRequest
{
    [Required]
    [EmailAddress]
    public string? Email { get; init; }

    [Required]
    public string? Password { get; init; }
}

public sealed class ResetEmployeePasswordRequest
{
    [Required]
    public string? NewPassword { get; init; }
}

public sealed record EmployeeAccountResponse(
    Guid Id,
    string Email,
    bool IsActive,
    bool IsLockedOut,
    DateTimeOffset? LockoutEndUtc,
    IReadOnlyList<string> Roles);
