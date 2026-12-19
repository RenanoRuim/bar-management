namespace BarManagement.Application.Finance;

public enum FinanceOperationStatus
{
    Success,
    AlreadyApplied,
    NotFound,
    Conflict,
    Cancelled,
    Overpayment,
    CategoryInactive,
    SystemCategoryProtected
}
