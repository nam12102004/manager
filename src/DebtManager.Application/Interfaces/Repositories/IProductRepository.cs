using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IProductRepository : IRepository<Product>
{
    Task<List<Product>> GetListAsync(string? search = null, int? supplierId = null, CancellationToken ct = default);
    Task<ProductPagedQueryResult> GetPagedAsync(string? search, int? supplierId, string? warehouse, string? sortBy, int page, int pageSize, string? category, CancellationToken ct = default);
    Task<Product?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default);
    Task<List<Product>> GetAllWithUnitsAsync(bool asNoTracking = false, CancellationToken ct = default);
    Task<Dictionary<int, Product>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default);
    Task<List<Product>> GetForInventoryReportAsync(IReadOnlyCollection<int>? productIds = null, CancellationToken ct = default);
    Task<bool> ExistsAsync(int id, CancellationToken ct = default);
    Task<bool> SkuExistsAsync(string sku, int? excludeId = null, CancellationToken ct = default);
    Task<List<string>> GetDistinctCategoriesAsync(CancellationToken ct = default);
    Task<List<Product>> GetLowStockAsync(CancellationToken ct = default);
}
