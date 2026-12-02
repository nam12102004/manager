using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class ExportVoucherRepository : Repository<ExportVoucher>, IExportVoucherRepository
{
    public ExportVoucherRepository(DebtManagerDbContext context) : base(context) { }

    private IQueryable<ExportVoucher> BuildFilteredQuery(
        int? customerId,
        int? supplierId,
        int? employeeId,
        string? warehouse,
        string? search,
        string? fromDate,
        string? toDate,
        string? date,
        string? month)
    {
        var query = Query()
            .Include(v => v.Customer)
            .Include(v => v.Supplier)
            .Include(v => v.Employee)
            .Include(v => v.Items)
                .ThenInclude(i => i.Product)
            .AsQueryable();

        if (customerId.HasValue) query = query.Where(v => v.CustomerId == customerId.Value);
        if (supplierId.HasValue) query = query.Where(v => v.SupplierId == supplierId.Value);
        if (employeeId.HasValue) query = query.Where(v => v.EmployeeId == employeeId.Value);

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
                (v.Customer != null && v.Customer.Name.ToLower().Contains(s)) ||
                (v.Supplier != null && v.Supplier.Name.ToLower().Contains(s)) ||
                (v.EmployeeName != null && v.EmployeeName.ToLower().Contains(s)) ||
                (v.Employee != null && v.Employee.Name.ToLower().Contains(s)) ||
                (v.Notes != null && v.Notes.ToLower().Contains(s)) ||
                v.Items.Any(i => i.Product != null && (
                    (i.Product.Sku != null && i.Product.Sku.ToLower().Contains(s)) ||
                    (i.Product.Name != null && i.Product.Name.ToLower().Contains(s)) ||
                    (i.Product.Barcode != null && i.Product.Barcode.ToLower().Contains(s)))));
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

    public async Task<List<ExportVoucher>> GetListAsync(
        int? customerId,
        string? month,
        string? fromDate,
        string? toDate,
        string? warehouse,
        int? employeeId,
        string? search,
        int? supplierId,
        CancellationToken ct = default)
    {
        return await BuildFilteredQuery(customerId, supplierId, employeeId, warehouse, search, fromDate, toDate, null, month)
            .OrderByDescending(v => v.Date)
            .ThenByDescending(v => v.Id)
            .ToListAsync(ct);
    }

    public async Task<ExportPagedQueryResult> GetPagedAsync(
        int? customerId,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        string? search,
        string? warehouse,
        int page,
        int pageSize,
        int? employeeId,
        int? supplierId,
        CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(customerId, supplierId, employeeId, warehouse, search, fromDate, toDate, date, month);
        var totalCount = await query.CountAsync(ct);

        var activeQuery = query.Where(v => v.Status != DomainConstants.VoucherStatuses.Cancelled);
        var totalSale = await activeQuery.SumAsync(v => (decimal?)v.TotalSale, ct) ?? 0;
        var totalPaid = await activeQuery.SumAsync(v => (decimal?)v.PaidAmount, ct) ?? 0;
        var totalDebt = await activeQuery.SumAsync(v => (decimal?)v.UnpaidAmount, ct) ?? 0;
        var totalCost = await activeQuery.SumAsync(v => (decimal?)v.TotalCost, ct) ?? 0;

        var items = await query
            .OrderByDescending(v => v.Date)
            .ThenByDescending(v => v.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new ExportPagedQueryResult
        {
            Items = items,
            TotalCount = totalCount,
            TotalSale = totalSale,
            TotalPaid = totalPaid,
            TotalDebt = totalDebt,
            TotalCost = totalCost
        };
    }

    public async Task<ExportVoucher?> GetByIdWithDetailsAsync(long id, CancellationToken ct = default)
    {
        return await Query()
            .Include(v => v.Customer)
            .Include(v => v.Supplier)
            .Include(v => v.Employee)
            .Include(v => v.Items)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(v => v.Id == id, ct);
    }

    public async Task<ExportVoucher?> GetByIdWithItemsAsync(long id, CancellationToken ct = default)
    {
        return await Query()
            .Include(v => v.Customer)
            .Include(v => v.Supplier)
            .Include(v => v.Items)
            .FirstOrDefaultAsync(v => v.Id == id, ct);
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
                Amount = v.TotalSale,
                Warehouse = v.Warehouse
            })
            .ToListAsync(ct);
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
                Amount = v.TotalSale,
                Warehouse = v.Warehouse
            })
            .ToListAsync(ct);
    }

    public async Task<List<ExportVoucher>> GetActiveByCustomerAsync(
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

    public async Task<List<ExportVoucher>> GetActiveBySupplierAsync(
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

    public async Task<decimal> SumActiveAfterDateAsync(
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

        return await query.SumAsync(v => (decimal?)v.TotalSale, ct) ?? 0;
    }

    public async Task<decimal> SumActiveAfterDateBySupplierAsync(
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

        return await query.SumAsync(v => (decimal?)v.TotalSale, ct) ?? 0;
    }

    public async Task<List<ExportVoucher>> GetActiveWithItemsForSalesReportAsync(
        string? warehouse,
        DateTime? fromDate,
        DateTime? toDateInclusive,
        CancellationToken ct = default)
    {
        var query = Query()
            .Include(v => v.Customer)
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

    public async Task<Dictionary<int, EmployeeExportStatItem>> GetEmployeeExportStatsAsync(
        IReadOnlyCollection<int> employeeIds,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        CancellationToken ct = default)
    {
        if (employeeIds.Count == 0) return new Dictionary<int, EmployeeExportStatItem>();

        var nullableIds = employeeIds.Select(id => (int?)id).ToList();
        var query = Query()
            .Where(v => v.EmployeeId != null && nullableIds.Contains(v.EmployeeId) && v.Status != DomainConstants.VoucherStatuses.Cancelled);

        var (start, end, endExclusive) = RepositoryFilterHelper.ResolveVoucherDateRange(fromDate, toDate, date, month);
        if (start.HasValue) query = query.Where(v => v.Date >= start.Value);
        if (end.HasValue)
        {
            query = endExclusive
                ? query.Where(v => v.Date < end.Value)
                : query.Where(v => v.Date <= end.Value);
        }

        return await query
            .GroupBy(v => v.EmployeeId!.Value)
            .Select(g => new EmployeeExportStatItem
            {
                EmployeeId = g.Key,
                Count = g.Count(),
                TotalValue = g.Sum(v => v.TotalSale)
            })
            .ToDictionaryAsync(x => x.EmployeeId, ct);
    }

    public async Task<EmployeeExportStatItem?> GetSingleEmployeeExportStatAsync(int employeeId, CancellationToken ct = default)
    {
        return await Query()
            .Where(v => v.EmployeeId == employeeId && v.Status != DomainConstants.VoucherStatuses.Cancelled)
            .GroupBy(v => v.EmployeeId!.Value)
            .Select(g => new EmployeeExportStatItem
            {
                EmployeeId = g.Key,
                Count = g.Count(),
                TotalValue = g.Sum(v => v.TotalSale)
            })
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<ExportVoucher>> GetByEmployeeIdAsync(int employeeId, CancellationToken ct = default)
    {
        return await Query()
            .Where(v => v.EmployeeId == employeeId)
            .ToListAsync(ct);
    }

    public async Task<List<ExportVoucher>> GetForEmployeeSalesExcelAsync(
        int? employeeId,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        CancellationToken ct = default)
    {
        var query = Query()
            .Include(v => v.Customer)
            .Include(v => v.Employee)
            .Include(v => v.Items)
                .ThenInclude(i => i.Product)
            .AsNoTracking()
            .AsQueryable();

        query = employeeId.HasValue && employeeId.Value > 0
            ? query.Where(v => v.EmployeeId == employeeId.Value)
            : query.Where(v => v.EmployeeId != null || !string.IsNullOrEmpty(v.EmployeeName));

        var (start, end, endExclusive) = RepositoryFilterHelper.ResolveVoucherDateRange(fromDate, toDate, date, month);
        if (start.HasValue) query = query.Where(v => v.Date >= start.Value);
        if (end.HasValue)
        {
            query = endExclusive
                ? query.Where(v => v.Date < end.Value)
                : query.Where(v => v.Date <= end.Value);
        }

        return await query
            .OrderByDescending(v => v.Date)
            .ThenByDescending(v => v.Id)
            .ToListAsync(ct);
    }

    public async Task<DateTime?> GetEarliestActiveDateAsync(CancellationToken ct = default)
    {
        return await Query()
            .Where(v => v.Status != DomainConstants.VoucherStatuses.Cancelled)
            .OrderBy(v => v.Date)
            .Select(v => (DateTime?)v.Date)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<ExportVoucher>> GetAllWithDetailsNoTrackingAsync(CancellationToken ct = default)
    {
        return await Query()
            .Include(v => v.Customer)
            .Include(v => v.Items)
                .ThenInclude(i => i.Product)
            .AsNoTracking()
            .OrderByDescending(v => v.Date)
            .ToListAsync(ct);
    }

    public async Task<List<ExportVoucher>> GetRecentInMonthAsync(
        DateTime start,
        DateTime endExclusive,
        int take = 6,
        CancellationToken ct = default)
    {
        return await Query()
            .Include(v => v.Customer)
            .Include(v => v.Supplier)
            .AsNoTracking()
            .Where(v => v.Date >= start && v.Date < endExclusive)
            .OrderByDescending(v => v.Date)
            .ThenByDescending(v => v.Id)
            .Take(take)
            .ToListAsync(ct);
    }
}
