using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface ICustomerDebtHistoryRepository : IRepository<CustomerDebtHistory>
{
    Task<List<CustomerDebtHistory>> GetByCustomerIdAsync(int customerId, string? month = null, string? fromDate = null, string? toDate = null, string? warehouse = null, CancellationToken ct = default);
    Task<List<CustomerDebtHistory>> GetFromDateAsync(DateTime start, IReadOnlyCollection<int>? customerIds = null, IReadOnlyCollection<string>? warehouses = null, CancellationToken ct = default);
    Task<List<CustomerDebtHistory>> GetManualAdjustmentsAsync(int customerId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<decimal> SumManualAdjustmentsAfterAsync(int customerId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
    Task<DateTime?> GetEarliestDateAsync(CancellationToken ct = default);
    Task<List<CustomerDebtHistory>> GetAllWithCustomerNoTrackingAsync(CancellationToken ct = default);
}
