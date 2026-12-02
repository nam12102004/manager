using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface ISupplierRepository : IRepository<Supplier>
{
    Task<List<Supplier>> GetListAsync(string? search = null, CancellationToken ct = default);
    Task<SupplierPagedQueryResult> GetPagedAsync(string? search, string? region, string? sortBy, int page, int pageSize, string? fromDate, string? toDate, string? priorityMetrics, CancellationToken ct = default);
    Task<Supplier?> GetByIdWithDebtsAsync(int id, CancellationToken ct = default);
    Task<List<Supplier>> GetAllWithDebtsAsync(IReadOnlyCollection<int>? supplierIds = null, bool asNoTracking = false, CancellationToken ct = default);
    Task<List<string>> GetDistinctRegionsAsync(CancellationToken ct = default);
    Task<bool> ExistsAsync(int id, CancellationToken ct = default);
}
