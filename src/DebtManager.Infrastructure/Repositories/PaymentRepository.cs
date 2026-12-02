using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class PaymentRepository : Repository<Payment>, IPaymentRepository
{
    public PaymentRepository(DebtManagerDbContext context) : base(context) { }

    private IQueryable<Payment> BuildFilteredQuery(
        int? supplierId,
        int? customerId,
        string? search,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        string? warehouse)
    {
        var query = Query()
            .Include(p => p.Supplier)
            .Include(p => p.Customer)
            .AsQueryable();

        if (supplierId.HasValue) query = query.Where(p => p.SupplierId == supplierId.Value);
        if (customerId.HasValue) query = query.Where(p => p.CustomerId == customerId.Value);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim();
            query = query.Where(p => p.Warehouse == wh);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(p => p.PaymentNumber.ToLower().Contains(s) ||
                                     (p.Supplier != null && ((p.Supplier.Code != null && p.Supplier.Code.ToLower().Contains(s)) || p.Supplier.Name.ToLower().Contains(s))) ||
                                     (p.Customer != null && ((p.Customer.Code != null && p.Customer.Code.ToLower().Contains(s)) || p.Customer.Name.ToLower().Contains(s))) ||
                                     (p.Notes != null && p.Notes.ToLower().Contains(s)));
        }

        var (start, end, endExclusive) = RepositoryFilterHelper.ResolveVoucherDateRange(fromDate, toDate, date, month);
        if (start.HasValue) query = query.Where(p => p.Date >= start.Value);
        if (end.HasValue)
        {
            query = endExclusive
                ? query.Where(p => p.Date < end.Value)
                : query.Where(p => p.Date <= end.Value);
        }

        return query;
    }

    public async Task<List<Payment>> GetListAsync(
        int? supplierId,
        int? customerId,
        string? search,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        string? warehouse,
        CancellationToken ct = default)
    {
        return await BuildFilteredQuery(supplierId, customerId, search, month, date, fromDate, toDate, warehouse)
            .OrderByDescending(p => p.Date)
            .ThenByDescending(p => p.Id)
            .ToListAsync(ct);
    }

    public async Task<PaymentPagedQueryResult> GetPagedAsync(
        int? supplierId,
        int? customerId,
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
        var query = BuildFilteredQuery(supplierId, customerId, search, month, date, fromDate, toDate, warehouse);
        var totalCount = await query.CountAsync(ct);
        var totalAmount = await query
            .Where(p => p.Status != DomainConstants.VoucherStatuses.Cancelled)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0;

        var items = await query
            .OrderByDescending(p => p.Date)
            .ThenByDescending(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PaymentPagedQueryResult
        {
            Items = items,
            TotalCount = totalCount,
            TotalAmount = totalAmount
        };
    }

    public async Task<Payment?> GetByIdWithPartnersAsync(long id, CancellationToken ct = default)
    {
        return await Query()
            .Include(p => p.Supplier)
            .Include(p => p.Customer)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<List<Payment>> GetByRelatedVoucherAsync(string voucherNumber, string relatedVoucherType, CancellationToken ct = default)
    {
        return await Query()
            .Where(p => p.RelatedVoucherId == voucherNumber && p.RelatedVoucherType == relatedVoucherType)
            .ToListAsync(ct);
    }

    public async Task<List<PartnerAmountItem>> GetActiveForCustomerSummaryAsync(
        IReadOnlyCollection<int> customerIds,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken ct = default)
    {
        if (customerIds.Count == 0) return new List<PartnerAmountItem>();

        var query = Query()
            .Where(p => p.CustomerId.HasValue && customerIds.Contains(p.CustomerId.Value) && p.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (startDate.HasValue) query = query.Where(p => p.Date >= startDate.Value);
        if (endDate.HasValue) query = query.Where(p => p.Date <= endDate.Value);

        return await query
            .Select(p => new PartnerAmountItem { PartnerId = p.CustomerId!.Value, Amount = p.Amount })
            .ToListAsync(ct);
    }

    public async Task<List<PartnerAmountItem>> GetActiveForSupplierSummaryAsync(
        IReadOnlyCollection<int> supplierIds,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken ct = default)
    {
        if (supplierIds.Count == 0) return new List<PartnerAmountItem>();

        var query = Query()
            .Where(p => p.SupplierId.HasValue && supplierIds.Contains(p.SupplierId.Value) && p.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (startDate.HasValue) query = query.Where(p => p.Date >= startDate.Value);
        if (endDate.HasValue) query = query.Where(p => p.Date <= endDate.Value);

        return await query
            .Select(p => new PartnerAmountItem { PartnerId = p.SupplierId!.Value, Amount = p.Amount })
            .ToListAsync(ct);
    }

    public async Task<List<Payment>> GetActiveByPartnerAsync(
        int? customerId,
        int? supplierId,
        string? warehouse = null,
        DateTime? startDate = null,
        DateTime? endExclusive = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .Where(p => p.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (customerId.HasValue) query = query.Where(p => p.CustomerId == customerId.Value);
        if (supplierId.HasValue) query = query.Where(p => p.SupplierId == supplierId.Value);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(p => p.Warehouse != null && p.Warehouse.ToLower() == wh);
        }

        if (startDate.HasValue) query = query.Where(p => p.Date >= startDate.Value);
        if (endExclusive.HasValue) query = query.Where(p => p.Date < endExclusive.Value);

        return await query.ToListAsync(ct);
    }

    public async Task<decimal> SumActiveAfterDateAsync(
        int? customerId,
        int? supplierId,
        string? warehouse,
        DateTime endExclusive,
        CancellationToken ct = default)
    {
        var query = Query()
            .Where(p => p.Status != DomainConstants.VoucherStatuses.Cancelled && p.Date >= endExclusive);

        if (customerId.HasValue) query = query.Where(p => p.CustomerId == customerId.Value);
        if (supplierId.HasValue) query = query.Where(p => p.SupplierId == supplierId.Value);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(p => p.Warehouse != null && p.Warehouse.ToLower() == wh);
        }

        return await query.SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
    }

    public async Task<decimal> SumActiveInRangeAsync(DateTime start, DateTime endExclusive, CancellationToken ct = default)
    {
        return await Query()
            .Where(p => p.Status != DomainConstants.VoucherStatuses.Cancelled && p.Date >= start && p.Date < endExclusive)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
    }

    public async Task<List<CashflowPaymentRecord>> GetCashflowRecordsAsync(
        DateTime start,
        DateTime endExclusive,
        string? partnerScope = null,
        IReadOnlyCollection<int>? customerIds = null,
        IReadOnlyCollection<int>? supplierIds = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .Where(p => p.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        p.Date >= start &&
                        p.Date < endExclusive &&
                        (p.CustomerId.HasValue || p.SupplierId.HasValue));

        if (partnerScope == "customer")
            query = query.Where(p => p.CustomerId.HasValue);
        else if (partnerScope == "supplier")
            query = query.Where(p => p.SupplierId.HasValue);

        if (customerIds != null && customerIds.Count > 0)
            query = query.Where(p => p.CustomerId.HasValue && customerIds.Contains(p.CustomerId.Value));
        if (supplierIds != null && supplierIds.Count > 0)
            query = query.Where(p => p.SupplierId.HasValue && supplierIds.Contains(p.SupplierId.Value));

        return await query.Select(p => new CashflowPaymentRecord
        {
            Date = p.Date,
            PaymentNumber = p.PaymentNumber,
            Amount = p.Amount,
            Method = p.Method,
            Notes = p.Notes,
            IsCustomer = p.CustomerId.HasValue,
            PartnerId = p.CustomerId ?? p.SupplierId ?? 0,
            PartnerCode = p.Customer != null ? p.Customer.Code : (p.Supplier != null ? p.Supplier.Code : ""),
            PartnerName = p.Customer != null ? p.Customer.Name : (p.Supplier != null ? p.Supplier.Name : "")
        }).ToListAsync(ct);
    }

    public async Task<DateTime?> GetEarliestActiveDateAsync(CancellationToken ct = default)
    {
        return await Query()
            .Where(p => p.Status != DomainConstants.VoucherStatuses.Cancelled)
            .OrderBy(p => p.Date)
            .Select(p => (DateTime?)p.Date)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<Payment>> GetAllWithPartnersNoTrackingAsync(CancellationToken ct = default)
    {
        return await Query()
            .Include(p => p.Supplier)
            .Include(p => p.Customer)
            .AsNoTracking()
            .OrderByDescending(p => p.Date)
            .ToListAsync(ct);
    }
}
