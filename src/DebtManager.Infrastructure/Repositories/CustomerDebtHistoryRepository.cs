using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class CustomerDebtHistoryRepository : Repository<CustomerDebtHistory>, ICustomerDebtHistoryRepository
{
    public CustomerDebtHistoryRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<CustomerDebtHistory>> GetByCustomerIdAsync(
        int customerId,
        string? month = null,
        string? fromDate = null,
        string? toDate = null,
        string? warehouse = null,
        CancellationToken ct = default)
    {
        var query = Query().AsNoTracking().Where(h => h.CustomerId == customerId);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim();
            query = query.Where(h => h.Warehouse == wh);
        }

        var (startDate, endExclusive) = RepositoryFilterHelper.ResolveHistoryDateRange(fromDate, toDate, month);
        if (startDate.HasValue) query = query.Where(h => h.CreatedAt >= startDate.Value);
        if (endExclusive.HasValue) query = query.Where(h => h.CreatedAt < endExclusive.Value);

        return await query
            .OrderByDescending(h => h.CreatedAt)
            .ThenByDescending(h => h.Id)
            .ToListAsync(ct);
    }

    public async Task<List<CustomerDebtHistory>> GetFromDateAsync(
        DateTime start,
        IReadOnlyCollection<int>? customerIds = null,
        IReadOnlyCollection<string>? warehouses = null,
        CancellationToken ct = default)
    {
        var query = Query().AsNoTracking().Where(h => h.CreatedAt >= start);

        if (customerIds != null)
        {
            query = query.Where(h => customerIds.Contains(h.CustomerId));
        }

        if (warehouses != null && warehouses.Count > 0)
        {
            var lowerWhs = warehouses.Select(w => w.ToLower()).ToList();
            query = query.Where(h => lowerWhs.Contains(h.Warehouse.ToLower()));
        }

        return await query.OrderBy(h => h.CreatedAt).ToListAsync(ct);
    }

    public async Task<List<CustomerDebtHistory>> GetManualAdjustmentsAsync(
        int customerId,
        string? warehouse = null,
        DateTime? startDate = null,
        DateTime? endExclusive = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .Where(h => h.CustomerId == customerId && h.SourceType == DomainConstants.SourceTypes.ManualAdjustment);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(h => h.Warehouse.ToLower() == wh);
        }

        if (startDate.HasValue) query = query.Where(h => h.CreatedAt >= startDate.Value);
        if (endExclusive.HasValue) query = query.Where(h => h.CreatedAt < endExclusive.Value);

        return await query.ToListAsync(ct);
    }

    public async Task<decimal> SumManualAdjustmentsAfterAsync(
        int customerId,
        string? warehouse,
        DateTime endExclusive,
        CancellationToken ct = default)
    {
        var query = Query()
            .Where(h => h.CustomerId == customerId &&
                        (h.SourceType == DomainConstants.SourceTypes.ManualAdjustment || h.SourceType == "init") &&
                        h.CreatedAt >= endExclusive);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(h => h.Warehouse.ToLower() == wh);
        }

        return await query.SumAsync(h => (decimal?)h.Delta, ct) ?? 0;
    }

    public async Task<DateTime?> GetEarliestDateAsync(CancellationToken ct = default)
    {
        return await Query()
            .OrderBy(h => h.CreatedAt)
            .Select(h => (DateTime?)h.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<CustomerDebtHistory>> GetAllWithCustomerNoTrackingAsync(CancellationToken ct = default)
    {
        return await Query()
            .Include(h => h.Customer)
            .AsNoTracking()
            .OrderByDescending(h => h.CreatedAt)
            .ToListAsync(ct);
    }
}
