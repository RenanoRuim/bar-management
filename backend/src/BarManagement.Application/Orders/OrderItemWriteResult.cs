using BarManagement.Domain.Orders;

namespace BarManagement.Application.Orders;

public sealed record OrderItemWriteResult(
    OrderOperationStatus Status,
    OrderItem? Item = null,
    int? CurrentStock = null);
