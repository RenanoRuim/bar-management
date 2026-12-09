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
