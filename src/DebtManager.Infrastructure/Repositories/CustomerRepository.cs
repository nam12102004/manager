using System.Linq.Expressions;
using DebtManager.Application.Common;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class CustomerRepository : Repository<Customer>, ICustomerRepository
{
    public CustomerRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<Customer>> GetListAsync(string? search = null, CancellationToken ct = default)
    {
        var query = Query()
            .Include(c => c.WarehouseDebts)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(c => c.Name.ToLower().Contains(s) ||
                                     c.Code.ToLower().Contains(s) ||
                                     (c.ContactName != null && c.ContactName.ToLower().Contains(s)) ||
                                     (c.PhonesJson != null && c.PhonesJson.ToLower().Contains(s)) ||
                                     (c.AddressesJson != null && c.AddressesJson.ToLower().Contains(s)) ||
                                     (c.Email != null && c.Email.ToLower().Contains(s)) ||
                                     (c.Region != null && c.Region.ToLower().Contains(s)));
        }

        return await query.OrderByDescending(c => c.Id).ToListAsync(ct);
    }

    public async Task<CustomerPagedQueryResult> GetPagedAsync(
        string? search,
        string? region,
        string? sortBy,
        int page,
        int pageSize,
        string? fromDate,
        string? toDate,
        string? priorityMetrics,
        CancellationToken ct = default)
    {
        var query = Query()
            .Include(c => c.WarehouseDebts)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(c => c.Name.ToLower().Contains(s) ||
                                     c.Code.ToLower().Contains(s) ||
                                     (c.ContactName != null && c.ContactName.ToLower().Contains(s)) ||
                                     (c.PhonesJson != null && c.PhonesJson.ToLower().Contains(s)) ||
                                     (c.AddressesJson != null && c.AddressesJson.ToLower().Contains(s)) ||
                                     (c.Email != null && c.Email.ToLower().Contains(s)) ||
                                     (c.Region != null && c.Region.ToLower().Contains(s)));
        }

        if (!string.IsNullOrWhiteSpace(region))
        {
            var r = region.Trim();
            if (r.Equals("NONE", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(c => string.IsNullOrEmpty(c.Region));
            }
            else if (!r.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                var rLower = r.ToLower();
                query = query.Where(c => c.Region != null && c.Region.ToLower() == rLower);
            }
        }

        var totalCount = await query.CountAsync(ct);
        var totalReceivables = await query.Where(c => c.Debt > 0).SumAsync(c => (decimal?)c.Debt, ct) ?? 0;
        var totalPayables = await query.Where(c => c.Debt < 0).SumAsync(c => (decimal?)(-c.Debt), ct) ?? 0;

        var priorityIds = BuildPriorityCustomerIds(query, priorityMetrics, fromDate, toDate);
        IOrderedQueryable<Customer> OrderFirst<TKey>(Expression<Func<Customer, TKey>> key, bool desc)
        {
            if (priorityIds == null)
            {
                return desc ? query.OrderByDescending(key) : query.OrderBy(key);
            }
            var prioritized = query.OrderByDescending(c => priorityIds.Contains(c.Id));
            return desc ? prioritized.ThenByDescending(key) : prioritized.ThenBy(key);
        }

        query = sortBy switch
        {
            "debt_desc" => OrderFirst(c => c.Debt, true).ThenByDescending(c => c.Id),
            "debt_asc" => OrderFirst(c => c.Debt, false).ThenByDescending(c => c.Id),
            _ => OrderFirst(c => c.Id, true)
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new CustomerPagedQueryResult
        {
            Items = items,
            TotalCount = totalCount,
            TotalReceivables = totalReceivables,
            TotalPayables = totalPayables
        };
    }

    private IQueryable<int>? BuildPriorityCustomerIds(IQueryable<Customer> filtered, string? priorityMetrics, string? fromDate, string? toDate)
    {
        var metrics = PriorityMetrics.Parse(priorityMetrics);
        if (metrics.IsEmpty) return null;

        var (start, end) = PriorityMetrics.ParseDateRange(fromDate, toDate);
        IQueryable<int>? ids = null;
        void Add(IQueryable<int> part) => ids = ids == null ? part : ids.Union(part);

        var exportWhs = metrics.Get("export");
        if (exportWhs.Count > 0)
        {
            var exports = _context.ExportVouchers.Where(v => v.Status != "cancelled");
            if (start.HasValue) exports = exports.Where(v => v.Date >= start.Value);
            if (end.HasValue) exports = exports.Where(v => v.Date <= end.Value);
            if (!exportWhs.Contains(PriorityMetrics.AllWarehouses))
            {
                var whs = exportWhs.ToList();
                exports = exports.Where(v => whs.Contains(v.Warehouse.ToLower()));
            }
            Add(exports.Where(v => v.CustomerId.HasValue).Select(v => v.CustomerId!.Value));
        }

        if (metrics.Has("receipt"))
        {
            var receipts = _context.Receipts.Where(r => r.CustomerId.HasValue);
            if (start.HasValue) receipts = receipts.Where(r => r.Date >= start.Value);
            if (end.HasValue) receipts = receipts.Where(r => r.Date <= end.Value);
            Add(receipts.Select(r => r.CustomerId!.Value));
        }

        if (metrics.Has("payment"))
        {
            var payments = _context.Payments.Where(p => p.CustomerId.HasValue && p.Status != "cancelled");
            if (start.HasValue) payments = payments.Where(p => p.Date >= start.Value);
            if (end.HasValue) payments = payments.Where(p => p.Date <= end.Value);
            Add(payments.Select(p => p.CustomerId!.Value));
        }

        var debtWhs = metrics.Get("debt");
        if (debtWhs.Count > 0)
        {
            if (debtWhs.Contains(PriorityMetrics.AllWarehouses))
            {
                Add(filtered.Where(c => c.Debt != 0).Select(c => c.Id));
            }
            var whs = debtWhs.Where(w => w != PriorityMetrics.AllWarehouses).ToList();
            if (whs.Count > 0)
            {
                Add(filtered.Where(c => c.WarehouseDebts.Any(d => d.Debt != 0 && whs.Contains(d.Warehouse.ToLower()))).Select(c => c.Id));
            }
        }

        return ids;
    }

    public async Task<Customer?> GetByIdWithDebtsAsync(int id, CancellationToken ct = default)
    {
        return await Query()
            .Include(c => c.WarehouseDebts)
            .FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<List<Customer>> GetAllWithDebtsAsync(
        IReadOnlyCollection<int>? customerIds = null,
        bool asNoTracking = false,
        CancellationToken ct = default)
    {
        var query = Query().Include(c => c.WarehouseDebts).AsQueryable();
        if (asNoTracking) query = query.AsNoTracking();
        if (customerIds != null && customerIds.Count > 0)
        {
            query = query.Where(c => customerIds.Contains(c.Id));
        }
        return await query.ToListAsync(ct);
    }

    public async Task<List<string>> GetDistinctRegionsAsync(CancellationToken ct = default)
    {
        return await Query()
            .Where(c => c.Region != null && c.Region != "")
            .Select(c => c.Region!)
            .Distinct()
            .OrderBy(r => r)
            .ToListAsync(ct);
    }

    public Task<bool> ExistsAsync(int id, CancellationToken ct = default)
        => Query().AnyAsync(c => c.Id == id, ct);

    public async Task<int> GetMaxIdAsync(CancellationToken ct = default)
        => await Query().MaxAsync(c => (int?)c.Id, ct) ?? 0;
}
