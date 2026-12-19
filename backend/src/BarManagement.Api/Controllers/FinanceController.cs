using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Application.Finance;
using BarManagement.Domain.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarManagement.Api.Controllers;

[ApiController]
[Authorize(Roles = RoleNames.Admin)]
[Route("api/finance")]
public sealed class FinanceController : ControllerBase
{
    private readonly IFinanceService _finance;

    public FinanceController(IFinanceService finance)
    {
        _finance = finance;
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<FinancialCategoryResponse>>> GetCategories(
        [FromQuery] FinancialCategoryKind? kind,
        CancellationToken cancellationToken)
    {
        var categories = await _finance.GetCategoriesAsync(kind, cancellationToken);
        return Ok(categories.Select(ToResponse).ToList());
    }

    [HttpPost("categories")]
    public async Task<ActionResult<FinancialCategoryResponse>> CreateCategory(
        CreateFinancialCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var category = await _finance.CreateCategoryAsync(
            request.Name!,
            request.Kind!.Value,
            cancellationToken);
        return CreatedAtAction(
            nameof(GetCategories),
            ToResponse(category));
    }

    [HttpPut("categories/{id:guid}")]
    public async Task<ActionResult<FinancialCategoryResponse>> UpdateCategory(
        Guid id,
        UpdateFinancialCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var category = await _finance.UpdateCategoryAsync(
            id,
            request.Name!,
            cancellationToken);
        return category is null
            ? NotFound()
            : Ok(ToResponse(category));
    }

    [HttpDelete("categories/{id:guid}")]
    public async Task<IActionResult> DeactivateCategory(
        Guid id,
        CancellationToken cancellationToken)
    {
        var status = await _finance.DeactivateCategoryAsync(id, cancellationToken);
        return status switch
        {
            FinanceOperationStatus.Success => NoContent(),
            FinanceOperationStatus.SystemCategoryProtected => Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Categoria padrao do sistema",
                Detail = "A categoria padrao de receita de vendas nao pode ser desativada."
            }),
            _ => NotFound()
        };
    }

    [HttpGet("entries")]
    public async Task<ActionResult<IReadOnlyList<FinancialEntryResponse>>> GetEntries(
        [FromQuery] FinancialEntryKind? kind,
        [FromQuery] FinancialEntryStatus? status,
        CancellationToken cancellationToken)
    {
        var entries = await _finance.GetEntriesAsync(kind, status, cancellationToken);
        return Ok(entries.Select(ToResponse).ToList());
    }

    [HttpGet("entries/{id:guid}")]
    public async Task<ActionResult<FinancialEntryResponse>> GetEntry(
        Guid id,
        CancellationToken cancellationToken)
    {
        var entry = await _finance.GetEntryAsync(id, cancellationToken);
        return entry is null ? NotFound() : Ok(ToResponse(entry));
    }

    [HttpPost("payables")]
    public async Task<ActionResult<FinancialEntryResponse>> CreatePayable(
        CreatePayableRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _finance.CreatePayableAsync(
            request.CategoryId!.Value,
            request.Description!,
            request.Amount!.Value,
            request.CompetenceDateUtc!.Value,
            request.DueDateUtc!.Value,
            userId.Value,
            request.Supplier,
            cancellationToken);
        if (result.Status == FinanceOperationStatus.CategoryInactive)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Categoria invalida",
                Detail = "Informe uma categoria ativa de despesa."
            });
        }

        if (result.Entry is null)
        {
            return Conflict();
        }

        var createdEntry = await _finance.GetEntryAsync(
            result.Entry.Id,
            cancellationToken);
        if (createdEntry is null)
        {
            return NotFound();
        }

        return CreatedAtAction(
            nameof(GetEntry),
            new { id = createdEntry.Id },
            ToResponse(createdEntry));
    }

    [HttpPost("entries/{id:guid}/adjustments")]
    public async Task<IActionResult> AdjustEntry(
        Guid id,
        AdjustFinancialEntryRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _finance.AdjustEntryAsync(
            id,
            request.OperationId!.Value,
            request.AmountDelta!.Value,
            request.Reason!,
            userId.Value,
            cancellationToken);
        return ToOperationResult(result);
    }

    [HttpPost("entries/{id:guid}/cancel")]
    public async Task<IActionResult> CancelEntry(
        Guid id,
        CancelFinancialEntryRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _finance.CancelEntryAsync(
            id,
            request.Reason!,
            userId.Value,
            cancellationToken);
        return ToOperationResult(result);
    }

    [HttpPost("entries/{id:guid}/payments")]
    public async Task<IActionResult> RegisterPayment(
        Guid id,
        RegisterFinancialPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _finance.RegisterPaymentAsync(
            id,
            request.OperationId!.Value,
            request.Amount!.Value,
            request.Method!.Value,
            request.PaidAtUtc!.Value,
            userId.Value,
            request.Note,
            cancellationToken);
        return ToOperationResult(result);
    }

    [HttpPost("payments/{id:guid}/estornar")]
    public async Task<IActionResult> EstornarPayment(
        Guid id,
        EstornarPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _finance.EstornarPaymentAsync(
            id,
            request.OperationId!.Value,
            request.Reason!,
            userId.Value,
            cancellationToken);
        return ToOperationResult(result);
    }

    private IActionResult ToOperationResult(FinanceOperationResult result)
    {
        if (result.Status is FinanceOperationStatus.Success or
            FinanceOperationStatus.AlreadyApplied)
        {
            if (result.Entry is not null)
            {
                return Ok(ToResponse(result.Entry));
            }

            if (result.Payment is not null)
            {
                return Ok(ToPaymentResponse(result.Payment));
            }

            return Ok();
        }

        if (result.Status == FinanceOperationStatus.NotFound)
        {
            return NotFound();
        }

        var title = result.Status switch
        {
            FinanceOperationStatus.Cancelled => "Lancamento cancelado",
            FinanceOperationStatus.Overpayment => "Pagamento excede o saldo",
            FinanceOperationStatus.CategoryInactive => "Categoria indisponivel",
            FinanceOperationStatus.SystemCategoryProtected => "Categoria padrao do sistema",
            FinanceOperationStatus.Conflict => "Operacao conflitante",
            _ => "Nao foi possivel concluir a operacao"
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

    private static FinancialCategoryResponse ToResponse(FinancialCategory category)
    {
        return new FinancialCategoryResponse(
            category.Id,
            category.Name,
            category.Kind,
            category.IsActive);
    }

    private static FinancialEntryResponse ToResponse(FinancialEntry entry)
    {
        var adjustedAmount = entry.AdjustedAmount;
        var paidAmount = entry.PaidAmount;
        var remainingAmount = decimal.Round(
            adjustedAmount - paidAmount,
            2,
            MidpointRounding.AwayFromZero);
        if (remainingAmount < 0)
        {
            remainingAmount = 0;
        }

        return new FinancialEntryResponse(
            entry.Id,
            entry.Kind,
            entry.CategoryId,
            entry.Category.Name,
            entry.Description,
            entry.Amount,
            adjustedAmount,
            paidAmount,
            remainingAmount,
            entry.CompetenceDateUtc,
            entry.DueDateUtc,
            entry.Status,
            entry.CreatedAtUtc,
            entry.CreatedByUserId,
            entry.UpdatedAtUtc,
            entry.UpdatedByUserId,
            entry.CancelledAtUtc,
            entry.CancelledByUserId,
            entry.CancellationReason,
            entry.SaleId,
            entry.Supplier,
            entry.Payments
                .OrderBy(payment => payment.PaidAtUtc)
                .Select(ToPaymentResponse)
                .ToList(),
            entry.Adjustments
                .OrderBy(adjustment => adjustment.CreatedAtUtc)
                .Select(adjustment => new FinancialEntryAdjustmentResponse(
                    adjustment.Id,
                    adjustment.OperationId,
                    adjustment.AmountDelta,
                    adjustment.Reason,
                    adjustment.CreatedAtUtc,
                    adjustment.CreatedByUserId))
                .ToList());
    }

    private static FinancialPaymentResponse ToPaymentResponse(
        FinancialPayment payment)
    {
        return new FinancialPaymentResponse(
            payment.Id,
            payment.EntryId,
            payment.OperationId,
            payment.Amount,
            payment.Method,
            payment.PaidAtUtc,
            payment.CreatedAtUtc,
            payment.CreatedByUserId,
            payment.Status,
            payment.EstornadoAtUtc,
            payment.EstornadoByUserId,
            payment.EstornoReason,
            payment.EstornoOperationId,
            payment.Note);
    }
}
