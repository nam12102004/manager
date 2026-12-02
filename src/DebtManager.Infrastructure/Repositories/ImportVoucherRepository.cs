using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class ImportVoucherRepository : Repository<ImportVoucher>, IImportVoucherRepository
{
    public ImportVoucherRepository(DebtManagerDbContext context) : base(context) { }

    private IQueryable<ImportVoucher> BuildFilteredQuery(
        int? supplierId,
        int? customerId,
        int? productId,
        string? warehouse,
        string? search,
        string? fromDate,
        string? toDate,
        string? date,
        string? month)
    {
        var query = Query()
            .Include(v => v.Supplier)
            .Include(v => v.Customer)
            .Include(v => v.Items)
                .ThenInclude(i => i.Product)
            .AsQueryable();

        if (supplierId.HasValue) query = query.Where(v => v.SupplierId == supplierId.Value);
        if (customerId.HasValue) query = query.Where(v => v.CustomerId == customerId.Value);
        if (productId.HasValue) query = query.Where(v => v.Items.Any(i => i.ProductId == productId.Value));

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim();
            query = query.Where(v => v.Warehouse == wh);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(v =>
                v.VoucherNumber.ToLower().Contains(s) ||
                (v.Supplier != null && v.Supplier.Name.ToLower().Contains(s)) ||
                (v.Customer != null && v.Customer.Name.ToLower().Contains(s)) ||
                (v.Notes != null && v.Notes.ToLower().Contains(s)) ||
                v.Items.Any(i =>
                    (i.Sku != null && i.Sku.ToLower().Contains(s)) ||
                    (i.ProductName != null && i.ProductName.ToLower().Contains(s)) ||
                    (i.Product != null && (
                        (i.Product.Sku != null && i.Product.Sku.ToLower().Contains(s)) ||
                        (i.Product.Name != null && i.Product.Name.ToLower().Contains(s)) ||
                        (i.Product.Barcode != null && i.Product.Barcode.ToLower().Contains(s))))));
        }

        var (start, end, endExclusive) = RepositoryFilterHelper.ResolveVoucherDateRange(fromDate, toDate, date, month);
        if (start.HasValue) query = query.Where(v => v.Date >= start.Value);
        if (end.HasValue)
        {
            query = endExclusive
                ? query.Where(v => v.Date < end.Value)
                : query.Where(v => v.Date <= end.Value);
        }

        return query;
    }

    public async Task<List<ImportVoucher>> GetListAsync(
        int? supplierId,
        string? month,
        string? fromDate,
        string? toDate,
        string? warehouse,
        string? search,
        int? customerId,
        int? productId,
        CancellationToken ct = default)
    {
        return await BuildFilteredQuery(supplierId, customerId, productId, warehouse, search, fromDate, toDate, null, month)
            .OrderByDescending(v => v.Date)
            .ThenByDescending(v => v.Id)
            .ToListAsync(ct);
    }

    public async Task<ImportPagedQueryResult> GetPagedAsync(
        int? supplierId,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        string? search,
        string? warehouse,
        int page,
        int pageSize,
        int? customerId,
        int? productId,
        CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(supplierId, customerId, productId, warehouse, search, fromDate, toDate, date, month);
        var totalCount = await query.CountAsync(ct);

        var activeQuery = query.Where(v => v.Status != DomainConstants.VoucherStatuses.Cancelled);
        var totalAmount = await activeQuery.SumAsync(v => (decimal?)v.TotalAmount, ct) ?? 0;
        var totalPaid = await activeQuery.SumAsync(v => (decimal?)v.PaidAmount, ct) ?? 0;
        var totalDebt = await activeQuery.SumAsync(v => (decimal?)v.UnpaidAmount, ct) ?? 0;

        var items = await query
            .OrderByDescending(v => v.Date)
            .ThenByDescending(v => v.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new ImportPagedQueryResult
        {
            Items = items,
            TotalCount = totalCount,
            TotalAmount = totalAmount,
            TotalPaid = totalPaid,
            TotalDebt = totalDebt
        };
    }

    public async Task<ImportVoucher?> GetByIdWithDetailsAsync(long id, CancellationToken ct = default)
    {
        return await Query()
            .Include(v => v.Supplier)
            .Include(v => v.Customer)
            .Include(v => v.Items)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(v => v.Id == id, ct);
    }

    public async Task<ImportVoucher?> GetByIdWithItemsAsync(long id, CancellationToken ct = default)
    {
        return await Query()
            .Include(v => v.Supplier)
            .Include(v => v.Customer)
            .Include(v => v.Items)
            .FirstOrDefaultAsync(v => v.Id == id, ct);
    }

    public async Task<List<PartnerAmountByWarehouseItem>> GetActiveForSupplierSummaryAsync(
        IReadOnlyCollection<int> supplierIds,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken ct = default)
    {
        if (supplierIds.Count == 0) return new List<PartnerAmountByWarehouseItem>();

        var query = Query()
            .Where(v => v.SupplierId.HasValue && supplierIds.Contains(v.SupplierId.Value) && v.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (startDate.HasValue) query = query.Where(v => v.Date >= startDate.Value);
        if (endDate.HasValue) query = query.Where(v => v.Date <= endDate.Value);

        return await query
            .Select(v => new PartnerAmountByWarehouseItem
            {
                PartnerId = v.SupplierId!.Value,
                Amount = v.TotalAmount,
                Warehouse = v.Warehouse
            })
            .ToListAsync(ct);
    }

    public async Task<List<PartnerAmountByWarehouseItem>> GetActiveForCustomerSummaryAsync(
        IReadOnlyCollection<int> customerIds,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken ct = default)
    {
        if (customerIds.Count == 0) return new List<PartnerAmountByWarehouseItem>();

        var query = Query()
            .Where(v => v.CustomerId.HasValue && customerIds.Contains(v.CustomerId.Value) && v.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (startDate.HasValue) query = query.Where(v => v.Date >= startDate.Value);
        if (endDate.HasValue) query = query.Where(v => v.Date <= endDate.Value);

        return await query
            .Select(v => new PartnerAmountByWarehouseItem
            {
                PartnerId = v.CustomerId!.Value,
                Amount = v.TotalAmount,
                Warehouse = v.Warehouse
            })
            .ToListAsync(ct);
    }

    public async Task<List<ImportVoucher>> GetActiveBySupplierAsync(
        int supplierId,
        string? warehouse = null,
        DateTime? startDate = null,
        DateTime? endExclusive = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .Where(v => v.SupplierId == supplierId && v.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(v => v.Warehouse.ToLower() == wh);
        }

        if (startDate.HasValue) query = query.Where(v => v.Date >= startDate.Value);
        if (endExclusive.HasValue) query = query.Where(v => v.Date < endExclusive.Value);

        return await query.ToListAsync(ct);
    }

    public async Task<List<ImportVoucher>> GetActiveByCustomerAsync(
        int customerId,
        string? warehouse = null,
        DateTime? startDate = null,
        DateTime? endExclusive = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .Where(v => v.CustomerId == customerId && v.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(v => v.Warehouse.ToLower() == wh);
        }

        if (startDate.HasValue) query = query.Where(v => v.Date >= startDate.Value);
        if (endExclusive.HasValue) query = query.Where(v => v.Date < endExclusive.Value);

        return await query.ToListAsync(ct);
    }

    public async Task<decimal> SumActiveAfterDateAsync(
        int supplierId,
        string? warehouse,
        DateTime endExclusive,
        CancellationToken ct = default)
    {
        var query = Query()
            .Where(v => v.SupplierId == supplierId &&
                        v.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        v.Date >= endExclusive);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(v => v.Warehouse.ToLower() == wh);
        }

        return await query.SumAsync(v => (decimal?)v.TotalAmount, ct) ?? 0;
    }

    public async Task<decimal> SumActiveAfterDateByCustomerAsync(
        int customerId,
        string? warehouse,
        DateTime endExclusive,
        CancellationToken ct = default)
    {
        var query = Query()
            .Where(v => v.CustomerId == customerId &&
                        v.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        v.Date >= endExclusive);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(v => v.Warehouse.ToLower() == wh);
        }

        return await query.SumAsync(v => (decimal?)v.TotalAmount, ct) ?? 0;
    }

    public async Task<List<ImportVoucher>> GetActiveWithItemsForSalesReportAsync(
        string? warehouse,
        DateTime? fromDate,
        DateTime? toDateInclusive,
        CancellationToken ct = default)
    {
        var query = Query()
            .Include(v => v.Supplier)
            .Include(v => v.Items)
                .ThenInclude(i => i.Product)
            .AsNoTracking()
            .Where(v => v.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(v => v.Warehouse.ToLower() == wh);
        }

        if (fromDate.HasValue) query = query.Where(v => v.Date >= fromDate.Value);
        if (toDateInclusive.HasValue) query = query.Where(v => v.Date <= toDateInclusive.Value);

        return await query.ToListAsync(ct);
    }

    public async Task<DateTime?> GetEarliestActiveDateAsync(CancellationToken ct = default)
    {
        return await Query()
            .Where(v => v.Status != DomainConstants.VoucherStatuses.Cancelled)
            .OrderBy(v => v.Date)
            .Select(v => (DateTime?)v.Date)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<ImportVoucher>> GetAllWithDetailsNoTrackingAsync(CancellationToken ct = default)
    {
        return await Query()
            .Include(v => v.Supplier)
            .Include(v => v.Items)
                .ThenInclude(i => i.Product)
            .AsNoTracking()
            .OrderByDescending(v => v.Date)
            .ToListAsync(ct);
    }

    public async Task<List<ImportVoucher>> GetRecentInMonthAsync(
        DateTime start,
        DateTime endExclusive,
        int take = 6,
        CancellationToken ct = default)
    {
        return await Query()
            .Include(v => v.Supplier)
            .Include(v => v.Customer)
            .AsNoTracking()
            .Where(v => v.Date >= start && v.Date < endExclusive)
            .OrderByDescending(v => v.Date)
            .ThenByDescending(v => v.Id)
            .Take(take)
            .ToListAsync(ct);
    }
}
