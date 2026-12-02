using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class ProductRepository : Repository<Product>, IProductRepository
{
    public ProductRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<Product>> GetListAsync(string? search = null, int? supplierId = null, CancellationToken ct = default)
    {
        var query = Query()
            .Include(p => p.Supplier)
            .Include(p => p.Units)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(s) ||
                                     p.Sku.ToLower().Contains(s) ||
                                     (p.Category != null && p.Category.ToLower().Contains(s)) ||
                                     (p.Barcode != null && p.Barcode.ToLower().Contains(s)) ||
                                     p.Units.Any(u => u.Barcode != null && u.Barcode.ToLower().Contains(s)) ||
                                     (p.Supplier != null && p.Supplier.Name.ToLower().Contains(s)));
        }

        if (supplierId.HasValue)
        {
            query = query.Where(p => p.SupplierId == supplierId.Value);
        }

        return await query.OrderByDescending(p => p.Id).ToListAsync(ct);
    }

    public async Task<ProductPagedQueryResult> GetPagedAsync(
        string? search,
        int? supplierId,
        string? warehouse,
        string? sortBy,
        int page,
        int pageSize,
        string? category,
        CancellationToken ct = default)
    {
        var query = Query()
            .Include(p => p.Supplier)
            .Include(p => p.Units)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(s) ||
                                     p.Sku.ToLower().Contains(s) ||
                                     (p.Category != null && p.Category.ToLower().Contains(s)) ||
                                     (p.Barcode != null && p.Barcode.ToLower().Contains(s)) ||
                                     p.Units.Any(u => u.Barcode != null && u.Barcode.ToLower().Contains(s)) ||
                                     (p.Supplier != null && p.Supplier.Name.ToLower().Contains(s)));
        }

        var supplierQuery = query;
        if (!string.IsNullOrWhiteSpace(category) && category != "ALL")
        {
            if (category == "NONE")
            {
                supplierQuery = supplierQuery.Where(p => p.Category == null || p.Category.Trim() == "");
            }
            else
            {
                var c = category.Trim();
                supplierQuery = supplierQuery.Where(p => p.Category != null && p.Category.Trim() == c);
            }
        }

        var supplierGroups = await supplierQuery
            .GroupBy(p => p.SupplierId ?? -1)
            .Select(g => new { SupplierId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var supplierCounts = new Dictionary<string, int>();
        foreach (var g in supplierGroups)
        {
            var key = g.SupplierId == -1 ? "NONE" : g.SupplierId.ToString();
            supplierCounts[key] = supplierCounts.GetValueOrDefault(key) + g.Count;
        }

        if (supplierId.HasValue)
        {
            if (supplierId.Value == -1)
            {
                query = query.Where(p => p.SupplierId == null);
            }
            else
            {
                query = query.Where(p => p.SupplierId == supplierId.Value);
            }
        }

        var categoryGroups = await query
            .GroupBy(p => p.Category ?? "")
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var categoryCounts = new Dictionary<string, int>();
        foreach (var g in categoryGroups)
        {
            var key = string.IsNullOrWhiteSpace(g.Category) ? "NONE" : g.Category.Trim();
            categoryCounts[key] = categoryCounts.GetValueOrDefault(key) + g.Count;
        }

        if (!string.IsNullOrWhiteSpace(category) && category != "ALL")
        {
            if (category == "NONE")
            {
                query = query.Where(p => p.Category == null || p.Category.Trim() == "");
            }
            else
            {
                var c = category.Trim();
                query = query.Where(p => p.Category != null && p.Category.Trim() == c);
            }
        }

        var wh = (warehouse ?? "overview").Trim().ToLower();
        var totalCount = await query.CountAsync(ct);

        decimal totalStockQty = 0;
        decimal totalCostVal = 0;
        decimal totalWholesaleVal = 0;
        decimal totalRetailVal = 0;

        if (wh == "warehouse1")
        {
            totalStockQty = await query.SumAsync(p => (decimal?)p.StockWarehouse1, ct) ?? 0;
            totalCostVal = await query.SumAsync(p => (decimal?)(p.StockWarehouse1 * p.UnitCost), ct) ?? 0;
            totalWholesaleVal = await query.SumAsync(p => (decimal?)(p.StockWarehouse1 * p.WholesalePrice), ct) ?? 0;
            totalRetailVal = await query.SumAsync(p => (decimal?)(p.StockWarehouse1 * p.RetailPrice), ct) ?? 0;
        }
        else if (wh == "warehouse2")
        {
            totalStockQty = await query.SumAsync(p => (decimal?)p.StockWarehouse2, ct) ?? 0;
            totalCostVal = await query.SumAsync(p => (decimal?)(p.StockWarehouse2 * p.UnitCost), ct) ?? 0;
            totalWholesaleVal = await query.SumAsync(p => (decimal?)(p.StockWarehouse2 * p.WholesalePrice), ct) ?? 0;
            totalRetailVal = await query.SumAsync(p => (decimal?)(p.StockWarehouse2 * p.RetailPrice), ct) ?? 0;
        }
        else if (wh == "warehouse3")
        {
            totalStockQty = await query.SumAsync(p => (decimal?)p.StockWarehouse3, ct) ?? 0;
            totalCostVal = await query.SumAsync(p => (decimal?)(p.StockWarehouse3 * p.UnitCost), ct) ?? 0;
            totalWholesaleVal = await query.SumAsync(p => (decimal?)(p.StockWarehouse3 * p.WholesalePrice), ct) ?? 0;
            totalRetailVal = await query.SumAsync(p => (decimal?)(p.StockWarehouse3 * p.RetailPrice), ct) ?? 0;
        }
        else
        {
            totalStockQty = await query.SumAsync(p => (decimal?)p.TotalStock, ct) ?? 0;
            totalCostVal = await query.SumAsync(p => (decimal?)(p.TotalStock * p.UnitCost), ct) ?? 0;
            totalWholesaleVal = await query.SumAsync(p => (decimal?)(p.TotalStock * p.WholesalePrice), ct) ?? 0;
            totalRetailVal = await query.SumAsync(p => (decimal?)(p.TotalStock * p.RetailPrice), ct) ?? 0;
        }

        var inStockFirst = wh switch
        {
            "warehouse1" => query.OrderByDescending(p => p.StockWarehouse1 > 0),
            "warehouse2" => query.OrderByDescending(p => p.StockWarehouse2 > 0),
            "warehouse3" => query.OrderByDescending(p => p.StockWarehouse3 > 0),
            _ => query.OrderByDescending(p => p.TotalStock > 0)
        };

        query = sortBy switch
        {
            "stock_desc" => wh switch
            {
                "warehouse1" => query.OrderByDescending(p => p.StockWarehouse1).ThenByDescending(p => p.Id),
                "warehouse2" => query.OrderByDescending(p => p.StockWarehouse2).ThenByDescending(p => p.Id),
                "warehouse3" => query.OrderByDescending(p => p.StockWarehouse3).ThenByDescending(p => p.Id),
                _ => query.OrderByDescending(p => p.TotalStock).ThenByDescending(p => p.Id)
            },
            "stock_asc" => wh switch
            {
                "warehouse1" => query.OrderBy(p => p.StockWarehouse1).ThenByDescending(p => p.Id),
                "warehouse2" => query.OrderBy(p => p.StockWarehouse2).ThenByDescending(p => p.Id),
                "warehouse3" => query.OrderBy(p => p.StockWarehouse3).ThenByDescending(p => p.Id),
                _ => query.OrderBy(p => p.TotalStock).ThenByDescending(p => p.Id)
            },
            "cost_desc" => inStockFirst.ThenByDescending(p => p.UnitCost).ThenByDescending(p => p.Id),
            "cost_asc" => inStockFirst.ThenBy(p => p.UnitCost).ThenByDescending(p => p.Id),
            "wholesale_desc" => inStockFirst.ThenByDescending(p => p.WholesalePrice).ThenByDescending(p => p.Id),
            "wholesale_asc" => inStockFirst.ThenBy(p => p.WholesalePrice).ThenByDescending(p => p.Id),
            "retail_desc" => inStockFirst.ThenByDescending(p => p.RetailPrice).ThenByDescending(p => p.Id),
            "retail_asc" => inStockFirst.ThenBy(p => p.RetailPrice).ThenByDescending(p => p.Id),
            _ => inStockFirst.ThenByDescending(p => p.Id)
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new ProductPagedQueryResult
        {
            Items = items,
            TotalCount = totalCount,
            TotalStockQty = totalStockQty,
            TotalCostVal = totalCostVal,
            TotalWholesaleVal = totalWholesaleVal,
            TotalRetailVal = totalRetailVal,
            CategoryCounts = categoryCounts,
            SupplierCounts = supplierCounts
        };
    }

    public async Task<Product?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default)
    {
        return await Query()
            .Include(p => p.Supplier)
            .Include(p => p.Units)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<List<Product>> GetAllWithUnitsAsync(bool asNoTracking = false, CancellationToken ct = default)
    {
        var query = Query().Include(p => p.Units).AsQueryable();
        if (asNoTracking) query = query.AsNoTracking();
        return await query.ToListAsync(ct);
    }

    public async Task<Dictionary<int, Product>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
        {
            return new Dictionary<int, Product>();
        }

        return await Query()
            .Where(p => idList.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);
    }

    public async Task<List<Product>> GetForInventoryReportAsync(IReadOnlyCollection<int>? productIds = null, CancellationToken ct = default)
    {
        var query = Query().Include(p => p.Units).AsNoTracking();
        if (productIds != null && productIds.Count > 0)
        {
            query = query.Where(p => productIds.Contains(p.Id));
        }

        return await query
            .OrderBy(p => p.Category ?? "")
            .ThenBy(p => p.Name)
            .ToListAsync(ct);
    }

    public Task<bool> ExistsAsync(int id, CancellationToken ct = default)
        => Query().AnyAsync(p => p.Id == id, ct);

    public async Task<bool> SkuExistsAsync(string sku, int? excludeId = null, CancellationToken ct = default)
    {
        var normalized = sku.Trim().ToLower();
        var query = Query().Where(p => p.Sku.ToLower() == normalized);
        if (excludeId.HasValue)
        {
            query = query.Where(p => p.Id != excludeId.Value);
        }
        return await query.AnyAsync(ct);
    }

    public async Task<List<string>> GetDistinctCategoriesAsync(CancellationToken ct = default)
    {
        return await Query()
            .Where(p => !string.IsNullOrWhiteSpace(p.Category))
            .Select(p => p.Category!)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync(ct);
    }

    public async Task<List<Product>> GetLowStockAsync(CancellationToken ct = default)
    {
        return await Query()
            .AsNoTracking()
            .Where(p => p.ReorderPoint > 0 && p.TotalStock <= p.ReorderPoint)
            .OrderBy(p => p.TotalStock)
            .ThenBy(p => p.Name)
            .ToListAsync(ct);
    }
}
