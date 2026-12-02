using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IStockHistoryRepository : IRepository<StockHistory>
{
    Task<List<StockHistory>> GetByProductIdAsync(int productId, string? month = null, string? fromDate = null, string? toDate = null, CancellationToken ct = default);
    Task<List<StockHistory>> GetByDateRangeAsync(DateTime? start, DateTime? endExclusive, CancellationToken ct = default);
    Task<List<StockHistory>> GetManualAdjustmentsAsync(int productId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<decimal> SumManualAdjustmentsAfterAsync(int productId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
    Task<List<StockHistory>> GetAllWithProductNoTrackingAsync(CancellationToken ct = default);
}
