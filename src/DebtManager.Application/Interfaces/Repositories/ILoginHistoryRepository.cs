using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface ILoginHistoryRepository : IRepository<LoginHistory>
{
    Task<List<LoginHistory>> GetListAsync(string? username = null, bool? isSuccess = null, string? q = null, int limit = 100, CancellationToken ct = default);
    Task<PagedListModel<LoginHistory>> GetPagedAsync(string? username = null, bool? isSuccess = null, string? q = null, int page = 1, int pageSize = 15, CancellationToken ct = default);
    Task<(int TotalLogins, int SuccessfulLogins, int FailedLogins)> GetSummaryCountsAsync(CancellationToken ct = default);
}
