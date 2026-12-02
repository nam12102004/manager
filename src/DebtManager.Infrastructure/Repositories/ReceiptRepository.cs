using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class ReceiptRepository : Repository<Receipt>, IReceiptRepository
{
    public ReceiptRepository(DebtManagerDbContext context) : base(context) { }

    private IQueryable<Receipt> BuildFilteredQuery(
        int? customerId,
        int? supplierId,
        string? search,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        string? warehouse)
    {
        var query = Query()
            .Include(r => r.Customer)
            .Include(r => r.Supplier)
            .AsQueryable();

        if (customerId.HasValue) query = query.Where(r => r.CustomerId == customerId.Value);
        if (supplierId.HasValue) query = query.Where(r => r.SupplierId == supplierId.Value);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim();
            query = query.Where(r => r.Warehouse == wh);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(r => r.ReceiptNumber.ToLower().Contains(s) ||
                                     (r.Customer != null && ((r.Customer.Code != null && r.Customer.Code.ToLower().Contains(s)) || r.Customer.Name.ToLower().Contains(s))) ||
                                     (r.Supplier != null && ((r.Supplier.Code != null && r.Supplier.Code.ToLower().Contains(s)) || r.Supplier.Name.ToLower().Contains(s))) ||
                                     (r.Notes != null && r.Notes.ToLower().Contains(s)));
        }

        var (start, end, endExclusive) = RepositoryFilterHelper.ResolveVoucherDateRange(fromDate, toDate, date, month);
        if (start.HasValue) query = query.Where(r => r.Date >= start.Value);
        if (end.HasValue)
        {
            query = endExclusive
                ? query.Where(r => r.Date < end.Value)
                : query.Where(r => r.Date <= end.Value);
        }

        return query;
    }

    public async Task<List<Receipt>> GetListAsync(
        int? customerId,
        int? supplierId,
        string? search,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        string? warehouse,
        CancellationToken ct = default)
    {
        return await BuildFilteredQuery(customerId, supplierId, search, month, date, fromDate, toDate, warehouse)
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.Id)
            .ToListAsync(ct);
    }

    public async Task<ReceiptPagedQueryResult> GetPagedAsync(
        int? customerId,
        int? supplierId,
        string? search,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        string? warehouse,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(customerId, supplierId, search, month, date, fromDate, toDate, warehouse);
        var totalCount = await query.CountAsync(ct);
        var totalAmount = await query.SumAsync(r => (decimal?)r.Amount, ct) ?? 0;

        var items = await query
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new ReceiptPagedQueryResult
        {
            Items = items,
            TotalCount = totalCount,
            TotalAmount = totalAmount
        };
    }

    public async Task<Receipt?> GetByIdWithPartnersAsync(long id, CancellationToken ct = default)
    {
        return await Query()
            .Include(r => r.Customer)
            .Include(r => r.Supplier)
            .FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<List<Receipt>> GetByRelatedVoucherAsync(string voucherNumber, string relatedVoucherType, CancellationToken ct = default)
    {
        return await Query()
            .Where(r => r.RelatedVoucherId == voucherNumber && r.RelatedVoucherType == relatedVoucherType)
            .ToListAsync(ct);
    }

    public async Task<List<PartnerAmountItem>> GetForCustomerSummaryAsync(
        IReadOnlyCollection<int> customerIds,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken ct = default)
    {
        if (customerIds.Count == 0) return new List<PartnerAmountItem>();

        var query = Query().Where(r => r.CustomerId.HasValue && customerIds.Contains(r.CustomerId.Value));
        if (startDate.HasValue) query = query.Where(r => r.Date >= startDate.Value);
        if (endDate.HasValue) query = query.Where(r => r.Date <= endDate.Value);

        return await query
            .Select(r => new PartnerAmountItem { PartnerId = r.CustomerId!.Value, Amount = r.Amount })
            .ToListAsync(ct);
    }

    public async Task<List<PartnerAmountItem>> GetForSupplierSummaryAsync(
        IReadOnlyCollection<int> supplierIds,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken ct = default)
    {
        if (supplierIds.Count == 0) return new List<PartnerAmountItem>();

        var query = Query().Where(r => r.SupplierId.HasValue && supplierIds.Contains(r.SupplierId.Value));
        if (startDate.HasValue) query = query.Where(r => r.Date >= startDate.Value);
        if (endDate.HasValue) query = query.Where(r => r.Date <= endDate.Value);

        return await query
            .Select(r => new PartnerAmountItem { PartnerId = r.SupplierId!.Value, Amount = r.Amount })
            .ToListAsync(ct);
    }

    public async Task<List<Receipt>> GetByPartnerAsync(
        int? customerId,
        int? supplierId,
        string? warehouse = null,
        DateTime? startDate = null,
        DateTime? endExclusive = null,
        CancellationToken ct = default)
    {
        var query = Query().AsNoTracking().AsQueryable();

        if (customerId.HasValue) query = query.Where(r => r.CustomerId == customerId.Value);
        if (supplierId.HasValue) query = query.Where(r => r.SupplierId == supplierId.Value);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(r => r.Warehouse != null && r.Warehouse.ToLower() == wh);
        }

        if (startDate.HasValue) query = query.Where(r => r.Date >= startDate.Value);
        if (endExclusive.HasValue) query = query.Where(r => r.Date < endExclusive.Value);

        return await query.ToListAsync(ct);
    }

    public async Task<decimal> SumAfterDateAsync(
        int? customerId,
        int? supplierId,
        string? warehouse,
        DateTime endExclusive,
        CancellationToken ct = default)
    {
        var query = Query().Where(r => r.Date >= endExclusive);

        if (customerId.HasValue) query = query.Where(r => r.CustomerId == customerId.Value);
        if (supplierId.HasValue) query = query.Where(r => r.SupplierId == supplierId.Value);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(r => r.Warehouse != null && r.Warehouse.ToLower() == wh);
        }

        return await query.SumAsync(r => (decimal?)r.Amount, ct) ?? 0;
    }

    public async Task<decimal> SumInRangeAsync(DateTime start, DateTime endExclusive, CancellationToken ct = default)
    {
        return await Query()
            .Where(r => r.Date >= start && r.Date < endExclusive)
            .SumAsync(r => (decimal?)r.Amount, ct) ?? 0;
    }

    public async Task<List<CashflowReceiptRecord>> GetCashflowRecordsAsync(
        DateTime start,
        DateTime endExclusive,
        string? partnerScope = null,
        IReadOnlyCollection<int>? customerIds = null,
        IReadOnlyCollection<int>? supplierIds = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .Where(r => r.Date >= start && r.Date < endExclusive && (r.CustomerId.HasValue || r.SupplierId.HasValue));

        if (partnerScope == "customer")
            query = query.Where(r => r.CustomerId.HasValue);
        else if (partnerScope == "supplier")
            query = query.Where(r => r.SupplierId.HasValue);

        if (customerIds != null && customerIds.Count > 0)
            query = query.Where(r => r.CustomerId.HasValue && customerIds.Contains(r.CustomerId.Value));
        if (supplierIds != null && supplierIds.Count > 0)
            query = query.Where(r => r.SupplierId.HasValue && supplierIds.Contains(r.SupplierId.Value));

        return await query.Select(r => new CashflowReceiptRecord
        {
            Date = r.Date,
            ReceiptNumber = r.ReceiptNumber,
            Amount = r.Amount,
            Method = r.Method,
            Notes = r.Notes,
            IsCustomer = r.CustomerId.HasValue,
            PartnerId = r.CustomerId ?? r.SupplierId ?? 0,
            PartnerCode = r.Customer != null ? r.Customer.Code : (r.Supplier != null ? r.Supplier.Code : ""),
            PartnerName = r.Customer != null ? r.Customer.Name : (r.Supplier != null ? r.Supplier.Name : "")
        }).ToListAsync(ct);
    }

    public async Task<DateTime?> GetEarliestDateAsync(CancellationToken ct = default)
    {
        return await Query()
            .OrderBy(r => r.Date)
            .Select(r => (DateTime?)r.Date)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<Receipt>> GetAllWithPartnersNoTrackingAsync(CancellationToken ct = default)
    {
        return await Query()
            .Include(r => r.Customer)
            .Include(r => r.Supplier)
            .AsNoTracking()
            .OrderByDescending(r => r.Date)
            .ToListAsync(ct);
    }
}
