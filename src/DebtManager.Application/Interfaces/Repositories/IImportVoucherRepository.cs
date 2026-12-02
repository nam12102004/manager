using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IImportVoucherRepository : IRepository<ImportVoucher>
{
    Task<List<ImportVoucher>> GetListAsync(int? supplierId, string? month, string? fromDate, string? toDate, string? warehouse, string? search, int? customerId, int? productId, CancellationToken ct = default);
    Task<ImportPagedQueryResult> GetPagedAsync(int? supplierId, string? month, string? date, string? fromDate, string? toDate, string? search, string? warehouse, int page, int pageSize, int? customerId, int? productId, CancellationToken ct = default);
    Task<ImportVoucher?> GetByIdWithDetailsAsync(long id, CancellationToken ct = default);
    Task<ImportVoucher?> GetByIdWithItemsAsync(long id, CancellationToken ct = default);
    Task<List<PartnerAmountByWarehouseItem>> GetActiveForSupplierSummaryAsync(IReadOnlyCollection<int> supplierIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<PartnerAmountByWarehouseItem>> GetActiveForCustomerSummaryAsync(IReadOnlyCollection<int> customerIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<ImportVoucher>> GetActiveBySupplierAsync(int supplierId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<List<ImportVoucher>> GetActiveByCustomerAsync(int customerId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<decimal> SumActiveAfterDateAsync(int supplierId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
    Task<decimal> SumActiveAfterDateByCustomerAsync(int customerId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
    Task<List<ImportVoucher>> GetActiveWithItemsForSalesReportAsync(string? warehouse, DateTime? fromDate, DateTime? toDateInclusive, CancellationToken ct = default);
    Task<DateTime?> GetEarliestActiveDateAsync(CancellationToken ct = default);
    Task<List<ImportVoucher>> GetAllWithDetailsNoTrackingAsync(CancellationToken ct = default);
    Task<List<ImportVoucher>> GetRecentInMonthAsync(DateTime start, DateTime endExclusive, int take = 6, CancellationToken ct = default);
}
