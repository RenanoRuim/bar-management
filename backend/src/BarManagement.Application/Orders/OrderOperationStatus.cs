namespace BarManagement.Application.Orders;

public enum OrderOperationStatus
{
    Success,
    AlreadyApplied,
    NotFound,
    Inactive,
    Closed,
    Conflict,
    InsufficientStock,
    EmptyOrder,
    TableHasOpenOrder,
    MenuUnavailable
}
