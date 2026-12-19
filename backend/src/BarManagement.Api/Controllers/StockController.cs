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
    private const long MaxImageBytes = 2 * 1024 * 1024;

    private readonly IProductService _productService;
    private readonly IWebHostEnvironment _environment;

    public StockController(
        IProductService productService,
        IWebHostEnvironment environment)
    {
        _productService = productService;
        _environment = environment;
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
            cancellationToken,
            request.ImageUrl);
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

        var existing = await _productService.GetByIdAsync(id, sector, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        var previousImage = existing.ImageUrl;
        var product = await _productService.UpdateDetailsAsync(
            id,
            request.Name!,
            request.SalePrice,
            request.Type,
            sector,
            cancellationToken,
            request.ImageUrl);
        if (product is null)
        {
            return NotFound();
        }

        if (!string.Equals(previousImage, product.ImageUrl, StringComparison.Ordinal))
        {
            TryDeleteLocalUpload(previousImage);
        }

        return Ok(ProductsControllerResponse.ToResponse(product));
    }

    [HttpPost("products/{id:guid}/image")]
    [Authorize(Roles = RoleNames.Admin)]
    [RequestSizeLimit(MaxImageBytes + 64 * 1024)]
    public async Task<ActionResult<ProductResponse>> UploadProductImage(
        string sectorName,
        Guid id,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        if (file is null || file.Length <= 0)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Imagem obrigatória",
                Detail = "Selecione um arquivo JPEG, PNG ou WebP."
            });
        }

        if (file.Length > MaxImageBytes)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Arquivo muito grande",
                Detail = "A imagem deve ter no máximo 2 MB."
            });
        }

        var existing = await _productService.GetByIdAsync(id, sector, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        await using var inputStream = file.OpenReadStream();
        var header = new byte[12];
        var headerRead = await ReadHeaderAsync(inputStream, header, cancellationToken);
        var extension = DetectImageExtension(header.AsSpan(0, headerRead));
        if (extension is null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Formato inválido",
                Detail = "Envie apenas imagens válidas nos formatos JPEG, PNG ou WebP."
            });
        }

        var productsUploadDir = Path.Combine(
            _environment.ContentRootPath,
            "uploads",
            "products");
        Directory.CreateDirectory(productsUploadDir);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var physicalPath = Path.Combine(productsUploadDir, fileName);
        inputStream.Position = 0;
        await using (var outputStream = System.IO.File.Create(physicalPath))
        {
            await inputStream.CopyToAsync(outputStream, cancellationToken);
        }

        var relativeUrl = $"/uploads/products/{fileName}";
        var previousImage = existing.ImageUrl;
        var updated = await _productService.UpdateImageAsync(
            id,
            sector,
            relativeUrl,
            cancellationToken);
        if (updated is null)
        {
            TryDeletePhysicalFile(physicalPath);
            return NotFound();
        }

        if (!string.Equals(previousImage, relativeUrl, StringComparison.Ordinal))
        {
            TryDeleteLocalUpload(previousImage);
        }

        return Ok(ProductsControllerResponse.ToResponse(updated));
    }

    [HttpDelete("products/{id:guid}/image")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<ProductResponse>> RemoveProductImage(
        string sectorName,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryParseSector(sectorName, out var sector))
        {
            return BadRequest("Setor inválido. Use Bar ou Cozinha.");
        }

        var existing = await _productService.GetByIdAsync(id, sector, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        var previousImage = existing.ImageUrl;
        var updated = await _productService.UpdateImageAsync(
            id,
            sector,
            imageUrl: null,
            cancellationToken);
        if (updated is null)
        {
            return NotFound();
        }

        TryDeleteLocalUpload(previousImage);
        return Ok(ProductsControllerResponse.ToResponse(updated));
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

    private static async Task<int> ReadHeaderAsync(
        Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(
                buffer.AsMemory(total, buffer.Length - total),
                cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    private static string? DetectImageExtension(ReadOnlySpan<byte> header)
    {
        // JPEG: FF D8 FF
        if (header.Length >= 3 &&
            header[0] == 0xFF &&
            header[1] == 0xD8 &&
            header[2] == 0xFF)
        {
            return ".jpg";
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (header.Length >= 8 &&
            header[0] == 0x89 &&
            header[1] == 0x50 &&
            header[2] == 0x4E &&
            header[3] == 0x47 &&
            header[4] == 0x0D &&
            header[5] == 0x0A &&
            header[6] == 0x1A &&
            header[7] == 0x0A)
        {
            return ".png";
        }

        // WebP: "RIFF" .... "WEBP"
        if (header.Length >= 12 &&
            header[0] == 0x52 &&
            header[1] == 0x49 &&
            header[2] == 0x46 &&
            header[3] == 0x46 &&
            header[8] == 0x57 &&
            header[9] == 0x45 &&
            header[10] == 0x42 &&
            header[11] == 0x50)
        {
            return ".webp";
        }

        return null;
    }

    private void TryDeleteLocalUpload(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl) ||
            !imageUrl.StartsWith("/uploads/products/", StringComparison.Ordinal))
        {
            return;
        }

        var fileName = Path.GetFileName(imageUrl);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return;
        }

        var uploadsDir = Path.GetFullPath(
            Path.Combine(_environment.ContentRootPath, "uploads", "products"));
        var candidate = Path.GetFullPath(Path.Combine(uploadsDir, fileName));
        if (candidate.StartsWith(uploadsDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            TryDeletePhysicalFile(candidate);
        }
    }

    private static void TryDeletePhysicalFile(string physicalPath)
    {
        try
        {
            if (System.IO.File.Exists(physicalPath))
            {
                System.IO.File.Delete(physicalPath);
            }
        }
        catch
        {
            // Cleanup failure must not break database update response.
        }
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
            product.Sector,
            product.ImageUrl);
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
