using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Application.Products;
using BarManagement.Domain.Products;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/stock/{sectorName}")]
public sealed class StockController : ControllerBase
{
    private readonly IProductService _productService;

    public StockController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpGet("products")]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> GetProducts(
        string sectorName,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        var products = await _productService.GetAllAsync(sector, cancellationToken);
        return Ok(products.Select(ProductsControllerResponse.ToResponse).ToList());
    }

    [HttpGet("products/{id:guid}/movements")]
    public async Task<ActionResult<IReadOnlyList<StockMovementResponse>>> GetMovements(
        string sectorName,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        var movements = await _productService.GetMovementsAsync(id, sector, cancellationToken);
        return movements is null
            ? NotFound()
            : Ok(movements.Select(ProductsControllerResponse.ToResponse).ToList());
    }

    [HttpPost("products")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<ProductResponse>> CreateProduct(
        string sectorName,
        CreateSectorProductRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        if (sector == StockSector.Bar &&
            (request.SalePrice is null || request.Type is null ||
             !Enum.IsDefined(request.Type.Value)))
        {
            return BadRequest("Produtos do Bar exigem preço e categoria válidos.");
        }

        if (sector == StockSector.Cozinha &&
            (request.SalePrice is not null || request.Type is not null))
        {
            return BadRequest("Produtos da Cozinha não usam preço nem categoria comercial.");
        }

        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var product = await _productService.CreateAsync(
            request.Name!,
            request.Quantity!.Value,
            sector,
            request.SalePrice,
            request.Type,
            userId.Value,
            cancellationToken);
        return CreatedAtAction(
            nameof(GetProducts),
            new { sectorName },
            ProductsControllerResponse.ToResponse(product));
    }

    [HttpPut("products/{id:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<ProductResponse>> UpdateProduct(
        string sectorName,
        Guid id,
        UpdateSectorProductRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        if (sector == StockSector.Bar &&
            (request.SalePrice is null || request.Type is null ||
             !Enum.IsDefined(request.Type.Value)))
        {
            return BadRequest("Produtos do Bar exigem preço e categoria válidos.");
        }

        if (sector == StockSector.Cozinha &&
            (request.SalePrice is not null || request.Type is not null))
        {
            return BadRequest("Produtos da Cozinha não usam preço nem categoria comercial.");
        }

        var product = await _productService.UpdateDetailsAsync(
            id,
            request.Name!,
            request.SalePrice,
            request.Type,
            sector,
            cancellationToken);
        return product is null
            ? NotFound()
            : Ok(ProductsControllerResponse.ToResponse(product));
    }

    [HttpDelete("products/{id:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> DeactivateProduct(
        string sectorName,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        return await _productService.DeactivateAsync(id, sector, cancellationToken)
            ? NoContent()
            : NotFound();
    }

    [HttpPost("products/{id:guid}/entries")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> AddStock(
        string sectorName,
        Guid id,
        StockChangeRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _productService.AddStockAsync(
            id,
            request.OperationId!.Value,
            request.Quantity!.Value,
            sector,
            userId.Value,
            cancellationToken);
        return ToStockChangeResult(result);
    }

    [HttpPost("products/{id:guid}/withdrawals")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<IActionResult> WithdrawStock(
        string sectorName,
        Guid id,
        StockChangeRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        if (request.Reason is null || !Enum.IsDefined(request.Reason.Value))
        {
            return BadRequest("Informe um motivo válido: Venda, ConsumoInterno ou Perda.");
        }

        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _productService.WithdrawStockAsync(
            id,
            request.OperationId!.Value,
            request.Quantity!.Value,
            sector,
            request.Reason.Value,
            userId.Value,
            cancellationToken);
        return ToStockChangeResult(result);
    }

    [HttpGet("internal-consumption/reviews")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<IReadOnlyList<InternalConsumptionReviewResponse>>> GetPendingReviews(
        string sectorName,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        var reviews = await _productService.GetPendingReviewsAsync(sector, cancellationToken);
        return Ok(reviews.Select(ToReviewResponse).ToList());
    }

    [HttpGet("internal-consumption/reviews/rejected")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<IReadOnlyList<InternalConsumptionReviewResponse>>> GetRejectedReviews(
        string sectorName,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        var reviews = await _productService.GetRejectedReviewsAsync(sector, cancellationToken);
        return Ok(reviews.Select(ToReviewResponse).ToList());
    }

    [HttpPost("internal-consumption/reviews/{reviewId:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> ReviewConsumption(
        string sectorName,
        Guid reviewId,
        ReviewInternalConsumptionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var reviewed = await _productService.ReviewConsumptionAsync(
            reviewId,
            sector,
            userId.Value,
            request.Approved!.Value,
            request.Reason!,
            cancellationToken);
        return reviewed ? NoContent() : NotFound();
    }

    [HttpPost("products/{id:guid}/adjustments")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> CompensateStock(
        string sectorName,
        Guid id,
        CompensatingStockRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _productService.CompensateStockAsync(
            id,
            request.OperationId!.Value,
            request.CompensatesMovementId!.Value,
            request.Delta!.Value,
            request.Justification!,
            sector,
            userId.Value,
            cancellationToken);
        return ToStockChangeResult(result);
    }

    private IActionResult ToStockChangeResult(StockChangeResult result)
    {
        if (result.Status is StockChangeStatus.Applied or StockChangeStatus.AlreadyApplied)
        {
            var movement = result.Movement!;
            return Ok(new StockChangeResponse(
                movement.Id,
                movement.OperationId,
                movement.ProductId,
                movement.Type,
                movement.Quantity,
                movement.QuantityAfter,
                movement.CreatedAtUtc,
                result.Status == StockChangeStatus.AlreadyApplied,
                movement.ExitReason,
                movement.CompensatesMovementId,
                movement.Justification));
        }

        if (result.Status == StockChangeStatus.ProductNotFound)
        {
            return NotFound();
        }

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = result.Status switch
            {
                StockChangeStatus.InsufficientStock => "Estoque insuficiente",
                StockChangeStatus.QuantityLimitExceeded => "Limite de quantidade excedido",
                StockChangeStatus.OperationIdConflict => "Identificador de operação reutilizado",
                _ => "Não foi possível aplicar a movimentação"
            },
            Detail = result.CurrentQuantity is null
                ? null
                : $"A quantidade disponível é {result.CurrentQuantity}."
        };
        if (result.CurrentQuantity is not null)
        {
            problem.Extensions["currentQuantity"] = result.CurrentQuantity;
        }

        return Conflict(problem);
    }

    private static InternalConsumptionReviewResponse ToReviewResponse(
        InternalConsumptionReview review)
    {
        return new InternalConsumptionReviewResponse(
            review.Id,
            review.MovementId,
            review.Movement.ProductId,
            review.Movement.Quantity,
            review.Movement.QuantityAfter,
            review.Movement.CreatedAtUtc,
            review.Movement.CreatedByUserId,
            review.Status,
            review.ReviewedAtUtc,
            review.ReviewedByUserId,
            review.ReviewReason);
    }

    private Guid? GetAuthenticatedUserId()
    {
        return Guid.TryParse(
            User.FindFirstValue(JwtRegisteredClaimNames.Sub),
            out var userId)
            ? userId
            : null;
    }

    private static bool TryParseSector(string sectorName, out StockSector sector)
    {
        if (string.Equals(sectorName, nameof(StockSector.Bar), StringComparison.OrdinalIgnoreCase))
        {
            sector = StockSector.Bar;
            return true;
        }

        if (string.Equals(sectorName, nameof(StockSector.Cozinha), StringComparison.OrdinalIgnoreCase))
        {
            sector = StockSector.Cozinha;
            return true;
        }

        sector = default;
        return false;
    }
}

internal static class ProductsControllerResponse
{
    internal static ProductResponse ToResponse(Product product)
    {
        return new ProductResponse(
            product.Id,
            product.Name,
            product.Quantity,
            product.SalePrice,
            product.Type,
            product.Sector);
    }

    internal static StockMovementResponse ToResponse(StockMovement movement)
    {
        return new StockMovementResponse(
            movement.Id,
            movement.OperationId,
            movement.ProductId,
            movement.Type,
            movement.Quantity,
            movement.QuantityAfter,
            movement.CreatedAtUtc,
            movement.CreatedByUserId,
            movement.ExitReason,
            movement.CompensatesMovementId,
            movement.Justification);
    }
}
