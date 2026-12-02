using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface ISupplierDebtHistoryRepository : IRepository<SupplierDebtHistory>
{
    Task<List<SupplierDebtHistory>> GetBySupplierIdAsync(int supplierId, string? month = null, string? fromDate = null, string? toDate = null, string? warehouse = null, CancellationToken ct = default);
    Task<List<SupplierDebtHistory>> GetFromDateAsync(DateTime start, IReadOnlyCollection<int>? supplierIds = null, IReadOnlyCollection<string>? warehouses = null, CancellationToken ct = default);
    Task<List<SupplierDebtHistory>> GetManualAdjustmentsAsync(int supplierId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<decimal> SumManualAdjustmentsAfterAsync(int supplierId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
    Task<DateTime?> GetEarliestDateAsync(CancellationToken ct = default);
    Task<List<SupplierDebtHistory>> GetAllWithSupplierNoTrackingAsync(CancellationToken ct = default);
}
