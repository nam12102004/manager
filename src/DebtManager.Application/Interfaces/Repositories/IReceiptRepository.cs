using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IReceiptRepository : IRepository<Receipt>
{
    Task<List<Receipt>> GetListAsync(int? customerId, int? supplierId, string? search, string? month, string? date, string? fromDate, string? toDate, string? warehouse, CancellationToken ct = default);
    Task<ReceiptPagedQueryResult> GetPagedAsync(int? customerId, int? supplierId, string? search, string? month, string? date, string? fromDate, string? toDate, string? warehouse, int page, int pageSize, CancellationToken ct = default);
    Task<Receipt?> GetByIdWithPartnersAsync(long id, CancellationToken ct = default);
    Task<List<Receipt>> GetByRelatedVoucherAsync(string voucherNumber, string relatedVoucherType, CancellationToken ct = default);
    Task<List<PartnerAmountItem>> GetForCustomerSummaryAsync(IReadOnlyCollection<int> customerIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<PartnerAmountItem>> GetForSupplierSummaryAsync(IReadOnlyCollection<int> supplierIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<Receipt>> GetByPartnerAsync(int? customerId, int? supplierId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<decimal> SumAfterDateAsync(int? customerId, int? supplierId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
    Task<decimal> SumInRangeAsync(DateTime start, DateTime endExclusive, CancellationToken ct = default);
    Task<List<CashflowReceiptRecord>> GetCashflowRecordsAsync(DateTime start, DateTime endExclusive, string? partnerScope = null, IReadOnlyCollection<int>? customerIds = null, IReadOnlyCollection<int>? supplierIds = null, CancellationToken ct = default);
    Task<DateTime?> GetEarliestDateAsync(CancellationToken ct = default);
    Task<List<Receipt>> GetAllWithPartnersNoTrackingAsync(CancellationToken ct = default);
}
