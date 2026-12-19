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
[Route("api/products")]
public sealed class ProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ProductResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        var products = await _productService.GetAllAsync(StockSector.Bar, cancellationToken);

        return Ok(products.Select(ToResponse).ToList());
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var product = await _productService.GetByIdAsync(id, StockSector.Bar, cancellationToken);

        if (product is null)
        {
            return NotFound();
        }

        return Ok(ToResponse(product));
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductResponse>> Create(
        CreateProductRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var product = await _productService.CreateAsync(
            request.Name!,
            request.Quantity!.Value,
            StockSector.Bar,
            request.SalePrice!.Value,
            request.Type!.Value,
            userId.Value,
            cancellationToken,
            request.ImageUrl);
        var response = ToResponse(product);

        return CreatedAtAction(
            nameof(GetById),
            new { id = product.Id },
            response);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductResponse>> Update(
        Guid id,
        UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        var product = await _productService.UpdateDetailsAsync(
            id,
            request.Name!,
            request.SalePrice!.Value,
            request.Type!.Value,
            StockSector.Bar,
            cancellationToken,
            request.ImageUrl);

        if (product is null)
        {
            return NotFound();
        }

        return Ok(ToResponse(product));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(
        Guid id,
        CancellationToken cancellationToken)
    {
        var deactivated = await _productService.DeactivateAsync(
            id,
            StockSector.Bar,
            cancellationToken);

        return deactivated ? NoContent() : NotFound();
    }

    [HttpGet("{id:guid}/movements")]
    [ProducesResponseType<IReadOnlyList<StockMovementResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<StockMovementResponse>>> GetMovements(
        Guid id,
        CancellationToken cancellationToken)
    {
        var movements = await _productService.GetMovementsAsync(
            id,
            StockSector.Bar,
            cancellationToken);

        if (movements is null)
        {
            return NotFound();
        }

        return Ok(movements.Select(ToMovementResponse).ToList());
    }

    [HttpPost("{id:guid}/entries")]
    [Authorize(Roles = RoleNames.Admin)]
    [ProducesResponseType<StockChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AddStock(
        Guid id,
        StockChangeRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _productService.AddStockAsync(
            id,
            request.OperationId!.Value,
            request.Quantity!.Value,
            StockSector.Bar,
            userId.Value,
            cancellationToken);

        return ToStockChangeActionResult(result);
    }

    [HttpPost("{id:guid}/withdrawals")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    [ProducesResponseType<StockChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> WithdrawStock(
        Guid id,
        StockChangeRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        if (request.Reason is null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Motivo obrigatório",
                Detail = "Informe Venda, ConsumoInterno ou Perda."
            });
        }

        var result = await _productService.WithdrawStockAsync(
            id,
            request.OperationId!.Value,
            request.Quantity!.Value,
            StockSector.Bar,
            request.Reason.Value,
            userId.Value,
            cancellationToken);

        return ToStockChangeActionResult(result);
    }

    private IActionResult ToStockChangeActionResult(StockChangeResult result)
    {
        if (result.Status is StockChangeStatus.Applied or StockChangeStatus.AlreadyApplied)
        {
            var movement = result.Movement!;
            var response = new StockChangeResponse(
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
                movement.Justification);

            return Ok(response);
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
            Detail = result.Status switch
            {
                StockChangeStatus.InsufficientStock =>
                    $"A quantidade disponível é {result.CurrentQuantity}.",
                StockChangeStatus.QuantityLimitExceeded =>
                    "A entrada ultrapassaria o limite de quantidade suportado.",
                StockChangeStatus.OperationIdConflict =>
                    "Este identificador já foi usado para outra movimentação.",
                _ => null
            }
        };

        if (result.CurrentQuantity is not null)
        {
            problem.Extensions["currentQuantity"] = result.CurrentQuantity;
        }

        return Conflict(problem);
    }

    private static ProductResponse ToResponse(Product product)
    {
        return new ProductResponse(
            product.Id,
            product.Name,
            product.Quantity,
            product.SalePrice,
            product.Type,
            product.Sector,
            product.ImageUrl);
    }

    private static StockMovementResponse ToMovementResponse(StockMovement movement)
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

    private Guid? GetAuthenticatedUserId()
    {
        return Guid.TryParse(
            User.FindFirstValue(JwtRegisteredClaimNames.Sub),
            out var userId)
            ? userId
            : null;
    }
}
