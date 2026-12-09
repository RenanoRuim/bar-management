using BarManagement.Domain.Orders;

namespace BarManagement.Application.Orders;

public sealed record OrderWriteResult(
    OrderOperationStatus Status,
    DiningOrder? Order = null,
    Sale? Sale = null);
