using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IPaymentRepository : IRepository<Payment>
{
    Task<List<Payment>> GetListAsync(int? supplierId, int? customerId, string? search, string? month, string? date, string? fromDate, string? toDate, string? warehouse, CancellationToken ct = default);
    Task<PaymentPagedQueryResult> GetPagedAsync(int? supplierId, int? customerId, string? search, string? month, string? date, string? fromDate, string? toDate, string? warehouse, int page, int pageSize, CancellationToken ct = default);
    Task<Payment?> GetByIdWithPartnersAsync(long id, CancellationToken ct = default);
    Task<List<Payment>> GetByRelatedVoucherAsync(string voucherNumber, string relatedVoucherType, CancellationToken ct = default);
    Task<List<PartnerAmountItem>> GetActiveForCustomerSummaryAsync(IReadOnlyCollection<int> customerIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<PartnerAmountItem>> GetActiveForSupplierSummaryAsync(IReadOnlyCollection<int> supplierIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<Payment>> GetActiveByPartnerAsync(int? customerId, int? supplierId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<decimal> SumActiveAfterDateAsync(int? customerId, int? supplierId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
    Task<decimal> SumActiveInRangeAsync(DateTime start, DateTime endExclusive, CancellationToken ct = default);
    Task<List<CashflowPaymentRecord>> GetCashflowRecordsAsync(DateTime start, DateTime endExclusive, string? partnerScope = null, IReadOnlyCollection<int>? customerIds = null, IReadOnlyCollection<int>? supplierIds = null, CancellationToken ct = default);
    Task<DateTime?> GetEarliestActiveDateAsync(CancellationToken ct = default);
    Task<List<Payment>> GetAllWithPartnersNoTrackingAsync(CancellationToken ct = default);
}
