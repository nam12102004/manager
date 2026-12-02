using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class AuditLogRepository : Repository<AuditLog>, IAuditLogRepository
{
    public AuditLogRepository(DebtManagerDbContext context) : base(context) { }

    private IQueryable<AuditLog> BuildFilteredQuery(
        string? entityName,
        string? action,
        string? username,
        string? q,
        DateTime? fromDate,
        DateTime? toDate)
    {
        var query = Query().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(entityName) && !entityName.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var ent = entityName.Trim().ToLower();
            query = query.Where(l => l.EntityName.ToLower() == ent);
        }

        if (!string.IsNullOrWhiteSpace(action) && !action.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var act = action.Trim().ToLower();
            query = query.Where(l => l.Action.ToLower() == act);
        }

        if (!string.IsNullOrWhiteSpace(username) && !username.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var usr = username.Trim().ToLower();
            query = query.Where(l => l.Username.ToLower() == usr);
        }

        if (fromDate.HasValue)
        {
            var start = DateTime.SpecifyKind(fromDate.Value, DateTimeKind.Utc);
            query = query.Where(l => l.CreatedAt >= start);
        }

        if (toDate.HasValue)
        {
            var toVal = DateTime.SpecifyKind(toDate.Value, DateTimeKind.Utc);
            if (toVal.TimeOfDay == TimeSpan.Zero)
            {
                var endExclusive = toVal.Date.AddDays(1);
                query = query.Where(l => l.CreatedAt < endExclusive);
            }
            else
            {
                query = query.Where(l => l.CreatedAt <= toVal);
            }
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var search = q.Trim().ToLower();
            query = query.Where(l =>
                l.EntityDisplayName.ToLower().Contains(search) ||
                l.EntityId.ToLower().Contains(search) ||
                (l.Details != null && l.Details.ToLower().Contains(search)) ||
                l.Username.ToLower().Contains(search));
        }

        return query;
    }

    public async Task<List<AuditLog>> GetListAsync(
        string? entityName = null,
        string? action = null,
        string? username = null,
        string? q = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        return await BuildFilteredQuery(entityName, action, username, q, fromDate, toDate)
            .OrderByDescending(l => l.CreatedAt)
            .Take(limit > 0 ? limit : 100)
            .ToListAsync(ct);
    }

    public async Task<PagedListModel<AuditLog>> GetPagedAsync(
        string? entityName = null,
        string? action = null,
        string? username = null,
        string? q = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(entityName, action, username, q, fromDate, toDate);
        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedListModel<AuditLog>
        {
            Items = items,
            TotalCount = totalCount
        };
    }

    public async Task<(int TotalEdits, int EditsToday, DateTime? LastActive)> GetSummaryCountsAsync(
        DateTime todayStartUtc,
        CancellationToken ct = default)
    {
        var totalEdits = await Query().CountAsync(ct);
        var editsToday = await Query().CountAsync(l => l.CreatedAt >= todayStartUtc, ct);
        var lastActive = await Query()
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => (DateTime?)l.CreatedAt)
            .FirstOrDefaultAsync(ct);

        return (totalEdits, editsToday, lastActive);
    }
}
