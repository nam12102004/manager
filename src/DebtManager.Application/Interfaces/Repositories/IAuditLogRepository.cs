using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IAuditLogRepository : IRepository<AuditLog>
{
    Task<List<AuditLog>> GetListAsync(string? entityName = null, string? action = null, string? username = null, string? q = null, DateTime? fromDate = null, DateTime? toDate = null, int limit = 100, CancellationToken ct = default);
    Task<PagedListModel<AuditLog>> GetPagedAsync(string? entityName = null, string? action = null, string? username = null, string? q = null, DateTime? fromDate = null, DateTime? toDate = null, int page = 1, int pageSize = 15, CancellationToken ct = default);
    Task<(int TotalEdits, int EditsToday, DateTime? LastActive)> GetSummaryCountsAsync(DateTime todayStartUtc, CancellationToken ct = default);
}
