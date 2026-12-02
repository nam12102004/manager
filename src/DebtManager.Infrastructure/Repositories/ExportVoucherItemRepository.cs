using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class ExportVoucherItemRepository : Repository<ExportVoucherItem>, IExportVoucherItemRepository
{
    public ExportVoucherItemRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<ProductWarehouseFlowItem>> GetWarehouseBreakdownByProductsAsync(
        IReadOnlyCollection<int> productIds,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken ct = default)
    {
        if (productIds.Count == 0) return new List<ProductWarehouseFlowItem>();

        var query = Query()
            .Where(i => productIds.Contains(i.ProductId) && i.ExportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (startDate.HasValue) query = query.Where(i => i.ExportVoucher.Date >= startDate.Value);
        if (endDate.HasValue) query = query.Where(i => i.ExportVoucher.Date <= endDate.Value);

        return await query
            .GroupBy(i => new { i.ProductId, Warehouse = i.ExportVoucher.Warehouse.ToLower() })
            .Select(g => new ProductWarehouseFlowItem
            {
                ProductId = g.Key.ProductId,
                Warehouse = g.Key.Warehouse,
                Qty = g.Sum(x => x.BaseQuantity > 0 ? x.BaseQuantity : x.Quantity),
                Amount = g.Sum(x => x.LineTotal)
            })
            .ToListAsync(ct);
    }

    public async Task<List<ExportVoucherItem>> GetActiveWithVoucherInRangeAsync(
        DateTime start,
        DateTime endExclusive,
        CancellationToken ct = default)
    {
        return await Query()
            .Include(i => i.ExportVoucher)
            .AsNoTracking()
            .Where(i => i.ExportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        i.ExportVoucher.Date >= start &&
                        i.ExportVoucher.Date < endExclusive)
            .ToListAsync(ct);
    }

    public async Task<List<string>> GetDistinctActiveWarehousesAsync(
        DateTime start,
        DateTime endExclusive,
        IReadOnlyCollection<int>? customerIds = null,
        IReadOnlyCollection<int>? productIds = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .Where(i => i.ExportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        i.ExportVoucher.Date >= start &&
                        i.ExportVoucher.Date < endExclusive);

        if (customerIds != null && customerIds.Count > 0)
        {
            query = query.Where(i => i.ExportVoucher.CustomerId.HasValue && customerIds.Contains(i.ExportVoucher.CustomerId.Value));
        }

        if (productIds != null && productIds.Count > 0)
        {
            query = query.Where(i => productIds.Contains(i.ProductId));
        }

        return await query
            .Select(i => i.ExportVoucher.Warehouse)
            .Where(w => !string.IsNullOrEmpty(w))
            .Distinct()
            .ToListAsync(ct);
    }

    public async Task<List<SalesExportRecord>> GetSalesReportRecordsAsync(
        DateTime start,
        DateTime endExclusive,
        IReadOnlyCollection<int>? customerIds = null,
        IReadOnlyCollection<string>? warehouses = null,
        IReadOnlyCollection<int>? productIds = null,
        IReadOnlyCollection<int>? employeeIds = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .Where(i => i.ExportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        i.ExportVoucher.Date >= start &&
                        i.ExportVoucher.Date < endExclusive);

        if (customerIds != null && customerIds.Count > 0)
            query = query.Where(i => i.ExportVoucher.CustomerId.HasValue && customerIds.Contains(i.ExportVoucher.CustomerId.Value));
        if (warehouses != null && warehouses.Count > 0)
            query = query.Where(i => warehouses.Contains(i.ExportVoucher.Warehouse));
        if (productIds != null && productIds.Count > 0)
            query = query.Where(i => productIds.Contains(i.ProductId));
        if (employeeIds != null && employeeIds.Count > 0)
            query = query.Where(i => i.ExportVoucher.EmployeeId.HasValue && employeeIds.Contains(i.ExportVoucher.EmployeeId.Value));

        var rawRecords = await query.Select(i => new
        {
            i.ExportVoucher.Date,
            i.ExportVoucher.VoucherNumber,
            i.ExportVoucher.CustomerId,
            CustomerCode = i.ExportVoucher.Customer != null ? i.ExportVoucher.Customer.Code : null,
            CustomerName = i.ExportVoucher.Customer != null ? i.ExportVoucher.Customer.Name : null,
            i.ExportVoucher.EmployeeId,
            VoucherEmployeeName = i.ExportVoucher.EmployeeName,
            EmployeeEntityName = i.ExportVoucher.Employee != null ? i.ExportVoucher.Employee.Name : null,
            i.ExportVoucher.Warehouse,
            i.ProductId,
            ProductSku = i.Product != null ? i.Product.Sku : null,
            ProductName = i.Product != null ? i.Product.Name : null,
            i.UnitName,
            ProductUom = i.Product != null ? i.Product.Uom : null,
            i.Quantity,
            Amount = i.LineTotal,
            Price = i.SalePrice
        }).ToListAsync(ct);

        return rawRecords.Select(r => new SalesExportRecord
        {
            Date = r.Date,
            VoucherNumber = r.VoucherNumber,
            CustomerId = r.CustomerId,
            CustomerCode = r.CustomerCode ?? string.Empty,
            CustomerName = r.CustomerName ?? string.Empty,
            EmployeeId = r.EmployeeId,
            EmployeeName = !string.IsNullOrEmpty(r.VoucherEmployeeName)
                ? r.VoucherEmployeeName
                : (r.EmployeeEntityName ?? string.Empty),
            Warehouse = r.Warehouse ?? string.Empty,
            ProductId = r.ProductId,
            ProductSku = !string.IsNullOrEmpty(r.ProductSku) ? r.ProductSku : $"SP{r.ProductId:D3}",
            ProductName = !string.IsNullOrEmpty(r.ProductName) ? r.ProductName : $"Sản phẩm #{r.ProductId}",
            Unit = !string.IsNullOrWhiteSpace(r.UnitName) ? r.UnitName : (r.ProductUom ?? string.Empty),
            Quantity = r.Quantity,
            Amount = r.Amount,
            Price = r.Price
        }).ToList();
    }

    public async Task<List<ExportVoucherItem>> GetActiveByProductWithPartnersAsync(
        int productId,
        string? warehouse = null,
        DateTime? startDate = null,
        DateTime? endExclusive = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .Include(i => i.ExportVoucher).ThenInclude(v => v.Customer)
            .Include(i => i.ExportVoucher).ThenInclude(v => v.Supplier)
            .AsNoTracking()
            .Where(i => i.ProductId == productId && i.ExportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(i => i.ExportVoucher.Warehouse.ToLower() == wh);
        }

        if (startDate.HasValue) query = query.Where(i => i.ExportVoucher.Date >= startDate.Value);
        if (endExclusive.HasValue) query = query.Where(i => i.ExportVoucher.Date < endExclusive.Value);

        return await query.ToListAsync(ct);
    }

    public async Task<decimal> SumActiveQuantityAfterDateAsync(
        int productId,
        string? warehouse,
        DateTime endExclusive,
        CancellationToken ct = default)
    {
        var query = Query()
            .Where(i => i.ProductId == productId &&
                        i.ExportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        i.ExportVoucher.Date >= endExclusive);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(i => i.ExportVoucher.Warehouse.ToLower() == wh);
        }

        return await query.SumAsync(i => (decimal?)(i.BaseQuantity > 0 ? i.BaseQuantity : i.Quantity), ct) ?? 0;
    }
}
