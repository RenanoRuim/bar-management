using BarManagement.Application.Reports;
using BarManagement.Domain.Finance;
using BarManagement.Domain.Orders;
using Microsoft.EntityFrameworkCore;

namespace BarManagement.Infrastructure.Persistence;

public sealed class FinanceReportRepository : IFinanceReportRepository
{
    private readonly BarManagementDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public FinanceReportRepository(
        BarManagementDbContext dbContext,
        TimeProvider? timeProvider = null)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<FinanceDashboardResponse> GetDashboardAsync(
        FinanceDashboardRequest request,
        CancellationToken cancellationToken)
    {
        var duration = request.EndUtc - request.StartUtc;
        var previousEnd = request.StartUtc;
        var previousStart = previousEnd - duration;
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var todaySaoPaulo = FinancialEntry.ToSaoPauloDate(now);

        var validatedSales = await SumValidatedSalesAsync(
            request.StartUtc,
            request.EndUtc,
            cancellationToken);
        var pendingSales = await SumPendingSalesAsync(
            request.StartUtc,
            request.EndUtc,
            cancellationToken);
        var pendingSalesCount = await CountPendingSalesAsync(
            request.StartUtc,
            request.EndUtc,
            cancellationToken);
        var returnedSales = await SumReturnedSalesAsync(
            request.StartUtc,
            request.EndUtc,
            cancellationToken);
        var returnedSalesCount = await CountReturnedSalesAsync(
            request.StartUtc,
            request.EndUtc,
            cancellationToken);

        var competenceEntries = await _dbContext.FinancialEntries
            .AsNoTracking()
            .Include(entry => entry.Category)
            .Include(entry => entry.Adjustments)
            .Include(entry => entry.Payments)
            .Where(entry =>
                entry.Status != FinancialEntryStatus.Cancelado &&
                entry.CompetenceDateUtc >= request.StartUtc &&
                entry.CompetenceDateUtc < request.EndUtc)
            .ToListAsync(cancellationToken);

        var competenceReceipts = RoundMoney(
            competenceEntries
                .Where(entry => entry.Kind == FinancialEntryKind.Receber)
                .Sum(entry => entry.AdjustedAmount));
        var competencePayments = RoundMoney(
            competenceEntries
                .Where(entry => entry.Kind == FinancialEntryKind.Pagar)
                .Sum(entry => entry.AdjustedAmount));

        var receivablesByCategory = GroupEntriesByCategory(
            competenceEntries,
            FinancialEntryKind.Receber);
        var payablesByCategory = GroupEntriesByCategory(
            competenceEntries,
            FinancialEntryKind.Pagar);

        var confirmedPayments = await (
            from payment in _dbContext.FinancialPayments.AsNoTracking()
            join entry in _dbContext.FinancialEntries.AsNoTracking()
                on payment.EntryId equals entry.Id
            where
                payment.Status == FinancialPaymentStatus.Confirmado &&
                payment.PaidAtUtc >= request.StartUtc &&
                payment.PaidAtUtc < request.EndUtc
            select new
            {
                entry.Kind,
                payment.Method,
                payment.Amount
            })
            .ToListAsync(cancellationToken);

        var inflowPayments = confirmedPayments
            .Where(item => item.Kind == FinancialEntryKind.Receber)
            .Select(item => (item.Method, item.Amount))
            .ToList();
        var outflowPayments = confirmedPayments
            .Where(item => item.Kind == FinancialEntryKind.Pagar)
            .Select(item => (item.Method, item.Amount))
            .ToList();

        var cashInflows = RoundMoney(inflowPayments.Sum(item => item.Amount));
        var cashOutflows = RoundMoney(outflowPayments.Sum(item => item.Amount));
        var cashInflowsByMethod = inflowPayments
            .GroupBy(item => item.Method)
            .Select(group => new FinanceAmountGroup(
                Label: group.Key.ToString(),
                Amount: RoundMoney(group.Sum(item => item.Amount))))
            .OrderBy(group => group.Label)
            .ToList();
        var cashOutflowsByMethod = outflowPayments
            .GroupBy(item => item.Method)
            .Select(group => new FinanceAmountGroup(
                Label: group.Key.ToString(),
                Amount: RoundMoney(group.Sum(item => item.Amount))))
            .OrderBy(group => group.Label)
            .ToList();

        var openEntries = await _dbContext.FinancialEntries
            .AsNoTracking()
            .Include(entry => entry.Adjustments)
            .Include(entry => entry.Payments)
            .Where(entry =>
                entry.Status != FinancialEntryStatus.Cancelado &&
                entry.Status != FinancialEntryStatus.Pago)
            .ToListAsync(cancellationToken);
        var receivablesOutstanding = RoundMoney(openEntries
            .Where(entry => entry.Kind == FinancialEntryKind.Receber)
            .Sum(entry => entry.AdjustedAmount - entry.PaidAmount));
        var payablesOutstanding = RoundMoney(openEntries
            .Where(entry => entry.Kind == FinancialEntryKind.Pagar)
            .Sum(entry => entry.AdjustedAmount - entry.PaidAmount));
        var overdueReceivables = RoundMoney(openEntries
            .Where(entry =>
                entry.Kind == FinancialEntryKind.Receber &&
                FinancialEntry.ToSaoPauloDate(entry.DueDateUtc) < todaySaoPaulo &&
                entry.AdjustedAmount > entry.PaidAmount)
            .Sum(entry => entry.AdjustedAmount - entry.PaidAmount));
        var overduePayables = RoundMoney(openEntries
            .Where(entry =>
                entry.Kind == FinancialEntryKind.Pagar &&
                FinancialEntry.ToSaoPauloDate(entry.DueDateUtc) < todaySaoPaulo &&
                entry.AdjustedAmount > entry.PaidAmount)
            .Sum(entry => entry.AdjustedAmount - entry.PaidAmount));

        var previousValidatedSales = await SumValidatedSalesAsync(
            previousStart,
            previousEnd,
            cancellationToken);
        var previousEntries = await _dbContext.FinancialEntries
            .AsNoTracking()
            .Include(entry => entry.Adjustments)
            .Where(entry =>
                entry.Status != FinancialEntryStatus.Cancelado &&
                entry.CompetenceDateUtc >= previousStart &&
                entry.CompetenceDateUtc < previousEnd)
            .ToListAsync(cancellationToken);
        var previousCompetenceReceipts = RoundMoney(previousEntries
            .Where(entry => entry.Kind == FinancialEntryKind.Receber)
            .Sum(entry => entry.AdjustedAmount));
        var previousCompetencePayments = RoundMoney(previousEntries
            .Where(entry => entry.Kind == FinancialEntryKind.Pagar)
            .Sum(entry => entry.AdjustedAmount));

        var previousInflow = await SumCashAsync(
            FinancialEntryKind.Receber,
            previousStart,
            previousEnd,
            cancellationToken);
        var previousOutflow = await SumCashAsync(
            FinancialEntryKind.Pagar,
            previousStart,
            previousEnd,
            cancellationToken);

        return new FinanceDashboardResponse(
            "BRL",
            request.StartUtc,
            request.EndUtc,
            previousStart,
            previousEnd,
            validatedSales,
            pendingSales,
            pendingSalesCount,
            returnedSales,
            returnedSalesCount,
            competenceReceipts,
            competencePayments,
            cashInflows,
            cashOutflows,
            overdueReceivables,
            overduePayables,
            receivablesOutstanding,
            payablesOutstanding,
            receivablesByCategory,
            payablesByCategory,
            cashInflowsByMethod,
            cashOutflowsByMethod,
            new FinanceDashboardComparison(
                previousValidatedSales,
                previousCompetenceReceipts,
                previousCompetencePayments,
                previousInflow,
                previousOutflow));
    }

    private async Task<decimal> SumValidatedSalesAsync(
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        var sales = await _dbContext.Sales
            .AsNoTracking()
            .Where(sale =>
                sale.Status == SaleStatus.Validada &&
                sale.ReviewedAtUtc != null &&
                sale.ReviewedAtUtc >= start &&
                sale.ReviewedAtUtc < end)
            .Select(sale => sale.Total)
            .ToListAsync(cancellationToken);
        return RoundMoney(sales.Sum());
    }

    private async Task<decimal> SumPendingSalesAsync(
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        var sales = await _dbContext.Sales
            .AsNoTracking()
            .Where(sale =>
                sale.Status == SaleStatus.Pendente &&
                sale.CreatedAtUtc >= start &&
                sale.CreatedAtUtc < end)
            .Select(sale => sale.Total)
            .ToListAsync(cancellationToken);
        return RoundMoney(sales.Sum());
    }

    private async Task<int> CountPendingSalesAsync(
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        return await _dbContext.Sales
            .AsNoTracking()
            .CountAsync(sale =>
                sale.Status == SaleStatus.Pendente &&
                sale.CreatedAtUtc >= start &&
                sale.CreatedAtUtc < end,
                cancellationToken);
    }

    private async Task<decimal> SumReturnedSalesAsync(
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        var sales = await _dbContext.Sales
            .AsNoTracking()
            .Where(sale =>
                sale.Status == SaleStatus.Devolvida &&
                sale.ReviewedAtUtc != null &&
                sale.ReviewedAtUtc >= start &&
                sale.ReviewedAtUtc < end)
            .Select(sale => sale.Total)
            .ToListAsync(cancellationToken);
        return RoundMoney(sales.Sum());
    }

    private async Task<int> CountReturnedSalesAsync(
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        return await _dbContext.Sales
            .AsNoTracking()
            .CountAsync(sale =>
                sale.Status == SaleStatus.Devolvida &&
                sale.ReviewedAtUtc != null &&
                sale.ReviewedAtUtc >= start &&
                sale.ReviewedAtUtc < end,
                cancellationToken);
    }

    private async Task<decimal> SumCashAsync(
        FinancialEntryKind kind,
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        var entries = await (
            from payment in _dbContext.FinancialPayments.AsNoTracking()
            join entry in _dbContext.FinancialEntries.AsNoTracking()
                on payment.EntryId equals entry.Id
            where
                payment.Status == FinancialPaymentStatus.Confirmado &&
                entry.Kind == kind &&
                payment.PaidAtUtc >= start &&
                payment.PaidAtUtc < end
            select payment.Amount)
            .ToListAsync(cancellationToken);
        return RoundMoney(entries.Sum());
    }

    private static IReadOnlyList<FinanceAmountGroup> GroupEntriesByCategory(
        IEnumerable<FinancialEntry> entries,
        FinancialEntryKind kind)
    {
        return entries
            .Where(entry => entry.Kind == kind)
            .GroupBy(entry => entry.Category.Name)
            .Select(group => new FinanceAmountGroup(
                Label: group.Key,
                Amount: RoundMoney(group.Sum(entry => entry.AdjustedAmount))))
            .OrderBy(group => group.Label)
            .ToList();
    }

    private static decimal RoundMoney(decimal value)
    {
        return decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
