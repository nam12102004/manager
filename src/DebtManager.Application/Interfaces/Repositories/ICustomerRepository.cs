using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface ICustomerRepository : IRepository<Customer>
{
    Task<List<Customer>> GetListAsync(string? search = null, CancellationToken ct = default);
    Task<CustomerPagedQueryResult> GetPagedAsync(string? search, string? region, string? sortBy, int page, int pageSize, string? fromDate, string? toDate, string? priorityMetrics, CancellationToken ct = default);
    Task<Customer?> GetByIdWithDebtsAsync(int id, CancellationToken ct = default);
    Task<List<Customer>> GetAllWithDebtsAsync(IReadOnlyCollection<int>? customerIds = null, bool asNoTracking = false, CancellationToken ct = default);
    Task<List<string>> GetDistinctRegionsAsync(CancellationToken ct = default);
    Task<bool> ExistsAsync(int id, CancellationToken ct = default);
    Task<int> GetMaxIdAsync(CancellationToken ct = default);
}
