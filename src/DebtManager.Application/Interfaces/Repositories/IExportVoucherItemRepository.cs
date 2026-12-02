using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IExportVoucherItemRepository : IRepository<ExportVoucherItem>
{
    Task<List<ProductWarehouseFlowItem>> GetWarehouseBreakdownByProductsAsync(IReadOnlyCollection<int> productIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<ExportVoucherItem>> GetActiveWithVoucherInRangeAsync(DateTime start, DateTime endExclusive, CancellationToken ct = default);
    Task<List<string>> GetDistinctActiveWarehousesAsync(DateTime start, DateTime endExclusive, IReadOnlyCollection<int>? customerIds = null, IReadOnlyCollection<int>? productIds = null, CancellationToken ct = default);
    Task<List<SalesExportRecord>> GetSalesReportRecordsAsync(DateTime start, DateTime endExclusive, IReadOnlyCollection<int>? customerIds = null, IReadOnlyCollection<string>? warehouses = null, IReadOnlyCollection<int>? productIds = null, IReadOnlyCollection<int>? employeeIds = null, CancellationToken ct = default);
    Task<List<ExportVoucherItem>> GetActiveByProductWithPartnersAsync(int productId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<decimal> SumActiveQuantityAfterDateAsync(int productId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
}
