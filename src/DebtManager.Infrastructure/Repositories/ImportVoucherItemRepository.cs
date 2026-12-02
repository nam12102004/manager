using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class ImportVoucherItemRepository : Repository<ImportVoucherItem>, IImportVoucherItemRepository
{
    public ImportVoucherItemRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<ImportVoucherItem>> GetByProductIdAsync(int productId, CancellationToken ct = default)
    {
        return await Query()
            .Where(i => i.ProductId == productId)
            .ToListAsync(ct);
    }

    public async Task<List<ProductWarehouseFlowItem>> GetWarehouseBreakdownByProductsAsync(
        IReadOnlyCollection<int> productIds,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken ct = default)
    {
        if (productIds.Count == 0) return new List<ProductWarehouseFlowItem>();

        var query = Query()
            .Where(i => productIds.Contains(i.ProductId) && i.ImportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (startDate.HasValue) query = query.Where(i => i.ImportVoucher.Date >= startDate.Value);
        if (endDate.HasValue) query = query.Where(i => i.ImportVoucher.Date <= endDate.Value);

        return await query
            .GroupBy(i => new { i.ProductId, Warehouse = i.ImportVoucher.Warehouse.ToLower() })
            .Select(g => new ProductWarehouseFlowItem
            {
                ProductId = g.Key.ProductId,
                Warehouse = g.Key.Warehouse,
                Qty = g.Sum(x => x.BaseQuantity > 0 ? x.BaseQuantity : x.Quantity),
                Amount = g.Sum(x => x.LineTotal)
            })
            .ToListAsync(ct);
    }

    public async Task<List<ImportVoucherItem>> GetActiveWithVoucherInRangeAsync(
        DateTime start,
        DateTime endExclusive,
        CancellationToken ct = default)
    {
        return await Query()
            .Include(i => i.ImportVoucher)
            .AsNoTracking()
            .Where(i => i.ImportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        i.ImportVoucher.Date >= start &&
                        i.ImportVoucher.Date < endExclusive)
            .ToListAsync(ct);
    }

    public async Task<List<string>> GetDistinctActiveWarehousesAsync(
        DateTime start,
        DateTime endExclusive,
        IReadOnlyCollection<int>? supplierIds = null,
        IReadOnlyCollection<int>? productIds = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .Where(i => i.ImportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        i.ImportVoucher.Date >= start &&
                        i.ImportVoucher.Date < endExclusive);

        if (supplierIds != null && supplierIds.Count > 0)
        {
            query = query.Where(i => i.ImportVoucher.SupplierId.HasValue && supplierIds.Contains(i.ImportVoucher.SupplierId.Value));
        }

        if (productIds != null && productIds.Count > 0)
        {
            query = query.Where(i => productIds.Contains(i.ProductId));
        }

        return await query
            .Select(i => i.ImportVoucher.Warehouse)
            .Where(w => !string.IsNullOrEmpty(w))
            .Distinct()
            .ToListAsync(ct);
    }

    public async Task<List<PurchaseImportRecord>> GetPurchaseReportRecordsAsync(
        DateTime start,
        DateTime endExclusive,
        IReadOnlyCollection<int>? supplierIds = null,
        IReadOnlyCollection<string>? warehouses = null,
        IReadOnlyCollection<int>? productIds = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .Where(i => i.ImportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        i.ImportVoucher.Date >= start &&
                        i.ImportVoucher.Date < endExclusive);

        if (supplierIds != null && supplierIds.Count > 0)
            query = query.Where(i => i.ImportVoucher.SupplierId.HasValue && supplierIds.Contains(i.ImportVoucher.SupplierId.Value));
        if (warehouses != null && warehouses.Count > 0)
            query = query.Where(i => warehouses.Contains(i.ImportVoucher.Warehouse));
        if (productIds != null && productIds.Count > 0)
            query = query.Where(i => productIds.Contains(i.ProductId));

        var rawRecords = await query.Select(i => new
        {
            i.ImportVoucher.Date,
            i.ImportVoucher.VoucherNumber,
            i.ImportVoucher.SupplierId,
            SupplierCode = i.ImportVoucher.Supplier != null ? i.ImportVoucher.Supplier.Code : null,
            SupplierName = i.ImportVoucher.Supplier != null ? i.ImportVoucher.Supplier.Name : null,
            i.ImportVoucher.Warehouse,
            i.ProductId,
            ProductSku = i.Product != null ? i.Product.Sku : null,
            ItemSku = i.Sku,
            ProductName = i.Product != null ? i.Product.Name : null,
            ItemProductName = i.ProductName,
            i.UnitName,
            ProductUom = i.Product != null ? i.Product.Uom : null,
            i.Quantity,
            Amount = i.LineTotal,
            Price = i.UnitPrice
        }).ToListAsync(ct);

        return rawRecords.Select(r => new PurchaseImportRecord
        {
            Date = r.Date,
            VoucherNumber = r.VoucherNumber,
            SupplierId = r.SupplierId,
            SupplierCode = r.SupplierCode ?? string.Empty,
            SupplierName = r.SupplierName ?? string.Empty,
            Warehouse = r.Warehouse ?? string.Empty,
            ProductId = r.ProductId,
            ProductSku = r.ProductSku ?? r.ItemSku ?? $"SP{r.ProductId:D3}",
            ProductName = r.ProductName ?? r.ItemProductName ?? $"Sản phẩm #{r.ProductId}",
            Unit = !string.IsNullOrWhiteSpace(r.UnitName) ? r.UnitName : (r.ProductUom ?? string.Empty),
            Quantity = r.Quantity,
            Amount = r.Amount,
            Price = r.Price
        }).ToList();
    }

    public async Task<List<ImportVoucherItem>> GetActiveByProductWithPartnersAsync(
        int productId,
        string? warehouse = null,
        DateTime? startDate = null,
        DateTime? endExclusive = null,
        CancellationToken ct = default)
    {
        var query = Query()
            .Include(i => i.ImportVoucher).ThenInclude(v => v.Supplier)
            .Include(i => i.ImportVoucher).ThenInclude(v => v.Customer)
            .AsNoTracking()
            .Where(i => i.ProductId == productId && i.ImportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(i => i.ImportVoucher.Warehouse.ToLower() == wh);
        }

        if (startDate.HasValue) query = query.Where(i => i.ImportVoucher.Date >= startDate.Value);
        if (endExclusive.HasValue) query = query.Where(i => i.ImportVoucher.Date < endExclusive.Value);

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
                        i.ImportVoucher.Status != DomainConstants.VoucherStatuses.Cancelled &&
                        i.ImportVoucher.Date >= endExclusive);

        if (!RepositoryFilterHelper.IsAllWarehouse(warehouse))
        {
            var wh = warehouse!.Trim().ToLower();
            query = query.Where(i => i.ImportVoucher.Warehouse.ToLower() == wh);
        }

        return await query.SumAsync(i => (decimal?)(i.BaseQuantity > 0 ? i.BaseQuantity : i.Quantity), ct) ?? 0;
    }
}
