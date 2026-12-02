using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IImportVoucherItemRepository : IRepository<ImportVoucherItem>
{
    Task<List<ImportVoucherItem>> GetByProductIdAsync(int productId, CancellationToken ct = default);
    Task<List<ProductWarehouseFlowItem>> GetWarehouseBreakdownByProductsAsync(IReadOnlyCollection<int> productIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<ImportVoucherItem>> GetActiveWithVoucherInRangeAsync(DateTime start, DateTime endExclusive, CancellationToken ct = default);
    Task<List<string>> GetDistinctActiveWarehousesAsync(DateTime start, DateTime endExclusive, IReadOnlyCollection<int>? supplierIds = null, IReadOnlyCollection<int>? productIds = null, CancellationToken ct = default);
    Task<List<PurchaseImportRecord>> GetPurchaseReportRecordsAsync(DateTime start, DateTime endExclusive, IReadOnlyCollection<int>? supplierIds = null, IReadOnlyCollection<string>? warehouses = null, IReadOnlyCollection<int>? productIds = null, CancellationToken ct = default);
    Task<List<ImportVoucherItem>> GetActiveByProductWithPartnersAsync(int productId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<decimal> SumActiveQuantityAfterDateAsync(int productId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
}
