using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BarManagement.Api.Contracts;
using BarManagement.Api.Security;
using BarManagement.Application.Orders;
using BarManagement.Domain.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarManagement.Api.Controllers;

[ApiController]
[Authorize]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderService _orders;

    public OrdersController(IOrderService orders)
    {
        _orders = orders;
    }

    [HttpGet("api/tables")]
    public async Task<ActionResult<IReadOnlyList<RestaurantTableResponse>>> GetTables(
        CancellationToken cancellationToken)
    {
        var tables = await _orders.GetTablesAsync(cancellationToken);
        return Ok(tables.Select(ToResponse).ToList());
    }

    [HttpPost("api/tables")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<RestaurantTableResponse>> CreateTable(
        CreateTableRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var table = await _orders.CreateTableAsync(request.Name!, userId.Value, cancellationToken);
        return CreatedAtAction(nameof(GetTables), ToResponse(table));
    }

    [HttpDelete("api/tables/{tableId:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> DeactivateTable(
        Guid tableId,
        CancellationToken cancellationToken)
    {
        var status = await _orders.DeactivateTableAsync(tableId, cancellationToken);
        return status switch
        {
            OrderOperationStatus.Success => NoContent(),
            OrderOperationStatus.TableHasOpenOrder => Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "A mesa possui pedido aberto"
            }),
            _ => NotFound()
        };
    }

    [HttpGet("api/tables/{tableId:guid}/orders")]
    public async Task<ActionResult<IReadOnlyList<DiningOrderResponse>>> GetActiveOrders(
        Guid tableId,
        CancellationToken cancellationToken)
    {
        var table = await _orders.GetTableAsync(tableId, cancellationToken);
        if (table is null)
        {
            return NotFound();
        }

        var orders = await _orders.GetActiveOrdersAsync(tableId, cancellationToken);
        return Ok(orders.Select(ToResponse).ToList());
    }

    [HttpPost("api/tables/{tableId:guid}/orders")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<ActionResult<DiningOrderResponse>> CreateOrder(
        Guid tableId,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _orders.CreateOrderAsync(tableId, userId.Value, cancellationToken);
        if (result.Status != OrderOperationStatus.Success || result.Order is null)
        {
            return NotFound();
        }

        var order = await _orders.GetOrderAsync(result.Order.Id, cancellationToken);
        return order is null
            ? NotFound()
            : CreatedAtAction(nameof(GetOrder), new { orderId = order.Id }, ToResponse(order));
    }

    [HttpGet("api/orders/{orderId:guid}")]
    public async Task<ActionResult<DiningOrderResponse>> GetOrder(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var order = await _orders.GetOrderAsync(orderId, cancellationToken);
        return order is null ? NotFound() : Ok(ToResponse(order));
    }

    [HttpPost("api/orders/{orderId:guid}/items")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<IActionResult> AddItem(
        Guid orderId,
        AddOrderItemRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _orders.AddItemAsync(
            orderId,
            request.OperationId!.Value,
            request.ProductId,
            request.MenuDishId,
            request.Quantity!.Value,
            userId.Value,
            cancellationToken);
        if (result.Status is OrderOperationStatus.Success or OrderOperationStatus.AlreadyApplied)
        {
            var order = await _orders.GetOrderAsync(orderId, cancellationToken);
            return order is null
                ? NotFound()
                : Ok(new
                {
                    alreadyApplied = result.Status == OrderOperationStatus.AlreadyApplied,
                    order = ToResponse(order)
                });
        }

        return ToOrderError(result.Status, result.CurrentStock);
    }

    [HttpPost("api/orders/{orderId:guid}/items/{itemId:guid}/reductions")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<IActionResult> ReduceItem(
        Guid orderId,
        Guid itemId,
        ReduceOrderItemRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _orders.ReduceItemAsync(
            orderId,
            itemId,
            request.OperationId!.Value,
            request.Quantity!.Value,
            request.Reason!,
            userId.Value,
            cancellationToken);
        if (result.Status is OrderOperationStatus.Success or OrderOperationStatus.AlreadyApplied)
        {
            var order = await _orders.GetOrderAsync(orderId, cancellationToken);
            return order is null
                ? NotFound()
                : Ok(new
                {
                    alreadyApplied = result.Status == OrderOperationStatus.AlreadyApplied,
                    order = ToResponse(order)
                });
        }

        return ToOrderError(result.Status, result.CurrentStock);
    }

    [HttpPost("api/orders/{orderId:guid}/close")]
    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Employee)]
    public async Task<IActionResult> CloseOrder(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _orders.CloseOrderAsync(orderId, userId.Value, cancellationToken);
        if (result.Status != OrderOperationStatus.Success || result.Sale is null)
        {
            return ToOrderError(result.Status);
        }

        var sale = await _orders.GetSaleAsync(result.Sale.Id, cancellationToken);
        return sale is null ? NotFound() : Ok(ToResponse(sale));
    }

    [HttpGet("api/menu/dishes")]
    public async Task<ActionResult<IReadOnlyList<MenuDishResponse>>> GetDishes(
        CancellationToken cancellationToken)
    {
        var dishes = await _orders.GetMenuDishesAsync(cancellationToken);
        return Ok(dishes.Select(ToResponse).ToList());
    }

    [HttpPost("api/menu/dishes")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<MenuDishResponse>> CreateDish(
        MenuDishRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var dish = await _orders.CreateMenuDishAsync(
            request.Name!,
            request.SalePrice!.Value,
            userId.Value,
            cancellationToken);
        return CreatedAtAction(nameof(GetDishes), ToResponse(dish));
    }

    [HttpPut("api/menu/dishes/{dishId:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<MenuDishResponse>> UpdateDish(
        Guid dishId,
        MenuDishRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var dish = await _orders.UpdateMenuDishAsync(
            dishId,
            request.Name!,
            request.SalePrice!.Value,
            userId.Value,
            cancellationToken);
        return dish is null ? NotFound() : Ok(ToResponse(dish));
    }

    [HttpDelete("api/menu/dishes/{dishId:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> DeactivateDish(
        Guid dishId,
        CancellationToken cancellationToken)
    {
        return await _orders.DeactivateMenuDishAsync(dishId, cancellationToken)
            ? NoContent()
            : NotFound();
    }

    [HttpGet("api/sales/pending")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<IReadOnlyList<SaleResponse>>> GetPendingSales(
        CancellationToken cancellationToken)
    {
        var sales = await _orders.GetPendingSalesAsync(cancellationToken);
        return Ok(sales.Select(ToResponse).ToList());
    }

    [HttpPost("api/sales/{saleId:guid}/validate")]
    [Authorize(Roles = RoleNames.Admin)]
    public Task<IActionResult> ValidateSale(
        Guid saleId,
        ReviewSaleRequest request,
        CancellationToken cancellationToken)
    {
        return ReviewSale(saleId, request, validated: true, cancellationToken);
    }

    [HttpPost("api/sales/{saleId:guid}/return")]
    [Authorize(Roles = RoleNames.Admin)]
    public Task<IActionResult> ReturnSale(
        Guid saleId,
        ReviewSaleRequest request,
        CancellationToken cancellationToken)
    {
        return ReviewSale(saleId, request, validated: false, cancellationToken);
    }

    private async Task<IActionResult> ReviewSale(
        Guid saleId,
        ReviewSaleRequest request,
        bool validated,
        CancellationToken cancellationToken)
    {
        var userId = GetAuthenticatedUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await _orders.ReviewSaleAsync(
            saleId,
            userId.Value,
            validated,
            request.Reason!,
            cancellationToken);
        if (result.Status != OrderOperationStatus.Success)
        {
            return ToOrderError(result.Status);
        }

        var sale = await _orders.GetSaleAsync(saleId, cancellationToken);
        return sale is null ? NotFound() : Ok(ToResponse(sale));
    }

    private IActionResult ToOrderError(OrderOperationStatus status, int? currentStock = null)
    {
        if (status == OrderOperationStatus.NotFound)
        {
            return NotFound();
        }

        var title = status switch
        {
            OrderOperationStatus.Closed => "Pedido fechado",
            OrderOperationStatus.InsufficientStock => "Estoque insuficiente",
            OrderOperationStatus.MenuUnavailable => "Prato indisponivel no cardapio",
            OrderOperationStatus.EmptyOrder => "Pedido sem itens válidos",
            OrderOperationStatus.Conflict => "Operação conflitante",
            _ => "Não foi possível concluir a operação"
        };
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = title,
            Detail = currentStock is null ? null : $"O saldo disponível é {currentStock}."
        };
        if (currentStock is not null)
        {
            problem.Extensions["currentStock"] = currentStock;
        }

        return Conflict(problem);
    }

    private Guid? GetAuthenticatedUserId()
    {
        return Guid.TryParse(
            User.FindFirstValue(JwtRegisteredClaimNames.Sub),
            out var userId)
            ? userId
            : null;
    }

    private static RestaurantTableResponse ToResponse(RestaurantTable table)
    {
        return new RestaurantTableResponse(table.Id, table.Name);
    }

    private static MenuDishResponse ToResponse(MenuDish dish)
    {
        return new MenuDishResponse(
            dish.Id,
            dish.Name,
            dish.SalePrice,
            dish.CreatedAtUtc,
            dish.CreatedByUserId,
            dish.UpdatedAtUtc,
            dish.UpdatedByUserId);
    }

    private static DiningOrderResponse ToResponse(DiningOrder order)
    {
        var items = order.Items.Select(ToResponse).ToList();
        return new DiningOrderResponse(
            order.Id,
            order.TableId,
            order.Table.Name,
            order.Status,
            order.CreatedAtUtc,
            order.CreatedByUserId,
            order.ClosedAtUtc,
            order.ClosedByUserId,
            items.Sum(item => item.Subtotal),
            items);
    }

    private static OrderItemResponse ToResponse(OrderItem item)
    {
        var adjustments = item.Adjustments
            .OrderBy(adjustment => adjustment.CreatedAtUtc)
            .Select(adjustment => new OrderItemAdjustmentResponse(
                adjustment.Id,
                adjustment.OperationId,
                adjustment.QuantityDelta,
                adjustment.Reason,
                adjustment.CreatedAtUtc,
                adjustment.CreatedByUserId))
            .ToList();
        var quantityRemaining = item.Quantity + adjustments.Sum(adjustment => adjustment.QuantityDelta);
        return new OrderItemResponse(
            item.Id,
            item.ProductId,
            item.MenuDishId,
            item.StockMovementId,
            item.OperationId,
            item.Name,
            item.Quantity,
            quantityRemaining,
            item.UnitPrice,
            quantityRemaining * item.UnitPrice,
            item.CreatedAtUtc,
            item.CreatedByUserId,
            adjustments);
    }

    private static SaleResponse ToResponse(Sale sale)
    {
        var order = sale.Order;
        var items = order.Items.Select(ToResponse).ToList();
        return new SaleResponse(
            sale.Id,
            sale.OrderId,
            order.TableId,
            order.Table.Name,
            sale.Total,
            sale.Status,
            sale.CreatedAtUtc,
            sale.ClosedByUserId,
            sale.ReviewedAtUtc,
            sale.ReviewedByUserId,
            sale.ReviewReason,
            items);
    }
}
