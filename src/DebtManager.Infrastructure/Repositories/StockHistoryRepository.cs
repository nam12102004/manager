using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class StockHistoryRepository : Repository<StockHistory>, IStockHistoryRepository
{
    public StockHistoryRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<StockHistory>> GetByProductIdAsync(
        int productId,
        string? month = null,
        string? fromDate = null,
        string? toDate = null,
        CancellationToken ct = default)
    {
        var query = Query().AsNoTracking().Where(h => h.ProductId == productId);
        var (start, end, endExclusive) = RepositoryFilterHelper.ResolveVoucherDateRange(fromDate, toDate, null, month);

        if (start.HasValue)
        {
            query = query.Where(h => h.ChangeDate >= start.Value);
        }

        if (end.HasValue)
        {
            query = endExclusive
                ? query.Where(h => h.ChangeDate < end.Value)
                : query.Where(h => h.ChangeDate <= end.Value);
        }

        return await query
            .OrderByDescending(h => h.CreatedAt)
            .ThenByDescending(h => h.Id)
            .ToListAsync(ct);
    }

    public async Task<List<StockHistory>> GetByDateRangeAsync(DateTime? start, DateTime? endExclusive, CancellationToken ct = default)
    {
        var query = Query().AsNoTracking().AsQueryable();

        if (start.HasValue)
        {
            query = query.Where(h => h.ChangeDate >= start.Value);
        }

        if (endExclusive.HasValue)
        {
            query = query.Where(h => h.ChangeDate < endExclusive.Value);
        }

        return await query.ToListAsync(ct);
    }

    public async Task<List<StockHistory>> GetManualAdjustmentsAsync(
        int productId,
        string? warehouse = null,
        DateTime? startDate = null,
        DateTime? endExclusive = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .Where(h => h.ProductId == productId && h.SourceType == DomainConstants.SourceTypes.ManualAdjustment);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(h => h.Warehouse.ToLower() == wh);
        }

        if (startDate.HasValue) query = query.Where(h => h.ChangeDate >= startDate.Value);
        if (endExclusive.HasValue) query = query.Where(h => h.ChangeDate < endExclusive.Value);

        return await query.ToListAsync(ct);
    }

    public async Task<decimal> SumManualAdjustmentsAfterAsync(
        int productId,
        string? warehouse,
        DateTime endExclusive,
        CancellationToken ct = default)
    {
        var query = Query()
            .Where(h => h.ProductId == productId &&
                        h.SourceType == DomainConstants.SourceTypes.ManualAdjustment &&
                        h.ChangeDate >= endExclusive);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(h => h.Warehouse.ToLower() == wh);
        }

        return await query.SumAsync(h => (decimal?)h.Delta, ct) ?? 0;
    }

    public async Task<List<StockHistory>> GetAllWithProductNoTrackingAsync(CancellationToken ct = default)
    {
        return await Query()
            .Include(s => s.Product)
            .AsNoTracking()
            .OrderByDescending(s => s.ChangeDate)
            .ToListAsync(ct);
    }
}
