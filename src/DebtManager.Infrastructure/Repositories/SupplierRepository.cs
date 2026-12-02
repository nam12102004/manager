using System.Linq.Expressions;
using DebtManager.Application.Common;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class SupplierRepository : Repository<Supplier>, ISupplierRepository
{
    public SupplierRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<Supplier>> GetListAsync(string? search = null, CancellationToken ct = default)
    {
        var query = Query()
            .Include(s => s.WarehouseDebts)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(sup => sup.Name.ToLower().Contains(s) ||
                                       sup.Code.ToLower().Contains(s) ||
                                       (sup.ContactName != null && sup.ContactName.ToLower().Contains(s)) ||
                                       (sup.PhonesJson != null && sup.PhonesJson.ToLower().Contains(s)) ||
                                       (sup.AddressesJson != null && sup.AddressesJson.ToLower().Contains(s)) ||
                                       (sup.Email != null && sup.Email.ToLower().Contains(s)) ||
                                       (sup.BankAccount != null && sup.BankAccount.ToLower().Contains(s)) ||
                                       (sup.Region != null && sup.Region.ToLower().Contains(s)));
        }

        return await query.OrderByDescending(sup => sup.Id).ToListAsync(ct);
    }

    public async Task<SupplierPagedQueryResult> GetPagedAsync(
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
            .Include(s => s.WarehouseDebts)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(sup => sup.Name.ToLower().Contains(s) ||
                                       sup.Code.ToLower().Contains(s) ||
                                       (sup.ContactName != null && sup.ContactName.ToLower().Contains(s)) ||
                                       (sup.PhonesJson != null && sup.PhonesJson.ToLower().Contains(s)) ||
                                       (sup.AddressesJson != null && sup.AddressesJson.ToLower().Contains(s)) ||
                                       (sup.Email != null && sup.Email.ToLower().Contains(s)) ||
                                       (sup.BankAccount != null && sup.BankAccount.ToLower().Contains(s)) ||
                                       (sup.Region != null && sup.Region.ToLower().Contains(s)));
        }

        if (!string.IsNullOrWhiteSpace(region))
        {
            var r = region.Trim();
            if (r.Equals("NONE", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(sup => string.IsNullOrEmpty(sup.Region));
            }
            else if (!r.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                var rLower = r.ToLower();
                query = query.Where(sup => sup.Region != null && sup.Region.ToLower() == rLower);
            }
        }

        var totalCount = await query.CountAsync(ct);
        var totalPayables = await query.Where(s => s.Debt < 0).SumAsync(s => (decimal?)(-s.Debt), ct) ?? 0;
        var totalPrepaid = await query.Where(s => s.Debt > 0).SumAsync(s => (decimal?)s.Debt, ct) ?? 0;

        var priorityIds = BuildPrioritySupplierIds(query, priorityMetrics, fromDate, toDate);
        IOrderedQueryable<Supplier> OrderFirst<TKey>(Expression<Func<Supplier, TKey>> key, bool desc)
        {
            if (priorityIds == null)
            {
                return desc ? query.OrderByDescending(key) : query.OrderBy(key);
            }
            var prioritized = query.OrderByDescending(s => priorityIds.Contains(s.Id));
            return desc ? prioritized.ThenByDescending(key) : prioritized.ThenBy(key);
        }

        query = sortBy switch
        {
            "debt_desc" => OrderFirst(s => s.Debt, false).ThenByDescending(s => s.Id),
            "debt_asc" => OrderFirst(s => s.Debt, true).ThenByDescending(s => s.Id),
            _ => OrderFirst(s => s.Id, true)
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new SupplierPagedQueryResult
        {
            Items = items,
            TotalCount = totalCount,
            TotalPayables = totalPayables,
            TotalPrepaid = totalPrepaid
        };
    }

    private IQueryable<int>? BuildPrioritySupplierIds(IQueryable<Supplier> filtered, string? priorityMetrics, string? fromDate, string? toDate)
    {
        var metrics = PriorityMetrics.Parse(priorityMetrics);
        if (metrics.IsEmpty) return null;

        var (start, end) = PriorityMetrics.ParseDateRange(fromDate, toDate);
        IQueryable<int>? ids = null;
        void Add(IQueryable<int> part) => ids = ids == null ? part : ids.Union(part);

        var importWhs = metrics.Get("import");
        if (importWhs.Count > 0)
        {
            var imports = _context.ImportVouchers.Where(v => v.Status != "cancelled");
            if (start.HasValue) imports = imports.Where(v => v.Date >= start.Value);
            if (end.HasValue) imports = imports.Where(v => v.Date <= end.Value);
            if (!importWhs.Contains(PriorityMetrics.AllWarehouses))
            {
                var whs = importWhs.ToList();
                imports = imports.Where(v => whs.Contains(v.Warehouse.ToLower()));
            }
            Add(imports.Where(v => v.SupplierId.HasValue).Select(v => v.SupplierId!.Value));
        }

        if (metrics.Has("receipt"))
        {
            var receipts = _context.Receipts.Where(r => r.SupplierId.HasValue);
            if (start.HasValue) receipts = receipts.Where(r => r.Date >= start.Value);
            if (end.HasValue) receipts = receipts.Where(r => r.Date <= end.Value);
            Add(receipts.Select(r => r.SupplierId!.Value));
        }

        if (metrics.Has("payment"))
        {
            var payments = _context.Payments.Where(p => p.SupplierId.HasValue && p.Status != "cancelled");
            if (start.HasValue) payments = payments.Where(p => p.Date >= start.Value);
            if (end.HasValue) payments = payments.Where(p => p.Date <= end.Value);
            Add(payments.Select(p => p.SupplierId!.Value));
        }

        var debtWhs = metrics.Get("debt");
        if (debtWhs.Count > 0)
        {
            if (debtWhs.Contains(PriorityMetrics.AllWarehouses))
            {
                Add(filtered.Where(s => s.Debt != 0).Select(s => s.Id));
            }
            var whs = debtWhs.Where(w => w != PriorityMetrics.AllWarehouses).ToList();
            if (whs.Count > 0)
            {
                Add(filtered.Where(s => s.WarehouseDebts.Any(d => d.Debt != 0 && whs.Contains(d.Warehouse.ToLower()))).Select(s => s.Id));
            }
        }

        return ids;
    }

    public async Task<Supplier?> GetByIdWithDebtsAsync(int id, CancellationToken ct = default)
    {
        return await Query()
            .Include(s => s.WarehouseDebts)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task<List<Supplier>> GetAllWithDebtsAsync(
        IReadOnlyCollection<int>? supplierIds = null,
        bool asNoTracking = false,
        CancellationToken ct = default)
    {
        var query = Query().Include(s => s.WarehouseDebts).AsQueryable();
        if (asNoTracking) query = query.AsNoTracking();
        if (supplierIds != null && supplierIds.Count > 0)
        {
            query = query.Where(s => supplierIds.Contains(s.Id));
        }
        return await query.ToListAsync(ct);
    }

    public async Task<List<string>> GetDistinctRegionsAsync(CancellationToken ct = default)
    {
        return await Query()
            .Where(s => s.Region != null && s.Region != "")
            .Select(s => s.Region!)
            .Distinct()
            .OrderBy(r => r)
            .ToListAsync(ct);
    }

    public Task<bool> ExistsAsync(int id, CancellationToken ct = default)
        => Query().AnyAsync(s => s.Id == id, ct);
}
