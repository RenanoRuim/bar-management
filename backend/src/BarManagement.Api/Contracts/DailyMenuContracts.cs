using System.ComponentModel.DataAnnotations;
using BarManagement.Domain.Orders;

namespace BarManagement.Api.Contracts;

public sealed class SaveDailyMenuRequest : IValidatableObject
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? MenuDate { get; init; }

    [Required]
    public List<DailyMenuItemRequest>? Items { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Items is null || Items.Count == 0)
        {
            yield return new ValidationResult(
                "O cardapio precisa conter pelo menos um prato.",
                [nameof(Items)]);
        }

        if (Items is not null &&
            Items.Select(item => item.DishId).Distinct().Count() != Items.Count)
        {
            yield return new ValidationResult(
                "O mesmo prato nao pode aparecer mais de uma vez.",
                [nameof(Items)]);
        }

        if (Items is not null &&
            Items.Any(item => item.DisplayOrder < 0))
        {
            yield return new ValidationResult(
                "A ordem dos pratos nao pode ser negativa.",
                [nameof(Items)]);
        }
    }
}

public sealed class DailyMenuItemRequest : IValidatableObject
{
    [Required]
    public Guid? DishId { get; init; }

    [Range(0, int.MaxValue)]
    public int DisplayOrder { get; init; }

    public bool IsAvailable { get; init; } = true;

    public decimal? Price { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DishId == Guid.Empty)
        {
            yield return new ValidationResult(
                "Prato invalido.",
                [nameof(DishId)]);
        }

        if (Price is <= 0)
        {
            yield return new ValidationResult(
                "O preco do dia deve ser maior que zero.",
                [nameof(Price)]);
        }
    }
}

public sealed class CopyDailyMenuRequest
{
    [Required]
    [RegularExpression(@".*\S.*")]
    public string? SourceDate { get; init; }

    [Required]
    [RegularExpression(@".*\S.*")]
    public string? TargetDate { get; init; }
}

public sealed class SetDailyMenuAvailabilityRequest
{
    [Required]
    public bool? IsAvailable { get; init; }
}

public sealed record DailyMenuItemResponse(
    Guid Id,
    Guid DishId,
    string DishName,
    decimal Price,
    int DisplayOrder,
    bool IsAvailable);

public sealed record DailyMenuResponse(
    Guid Id,
    DateOnly MenuDate,
    DailyMenuStatus Status,
    DateTime CreatedAtUtc,
    Guid CreatedByUserId,
    DateTime? PublishedAtUtc,
    Guid? PublishedByUserId,
    IReadOnlyList<DailyMenuItemResponse> Items);
