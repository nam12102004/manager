using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class LoginHistoryRepository : Repository<LoginHistory>, ILoginHistoryRepository
{
    public LoginHistoryRepository(DebtManagerDbContext context) : base(context) { }

    private IQueryable<LoginHistory> BuildFilteredQuery(string? username, bool? isSuccess, string? q)
    {
        var query = Query().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(username) && !username.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var usr = username.Trim().ToLower();
            query = query.Where(h => h.Username.ToLower() == usr);
        }

        if (isSuccess.HasValue)
        {
            query = query.Where(h => h.IsSuccess == isSuccess.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim().ToLower();
            query = query.Where(h =>
                h.Username.ToLower().Contains(s) ||
                (h.Device != null && h.Device.ToLower().Contains(s)) ||
                (h.Note != null && h.Note.ToLower().Contains(s)) ||
                (h.IpAddress != null && h.IpAddress.ToLower().Contains(s)));
        }

        return query;
    }

    public async Task<List<LoginHistory>> GetListAsync(
        string? username = null,
        bool? isSuccess = null,
        string? q = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        return await BuildFilteredQuery(username, isSuccess, q)
            .OrderByDescending(h => h.LoginTime)
            .Take(limit > 0 ? limit : 100)
            .ToListAsync(ct);
    }

    public async Task<PagedListModel<LoginHistory>> GetPagedAsync(
        string? username = null,
        bool? isSuccess = null,
        string? q = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(username, isSuccess, q);
        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(h => h.LoginTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedListModel<LoginHistory>
        {
            Items = items,
            TotalCount = totalCount
        };
    }

    public async Task<(int TotalLogins, int SuccessfulLogins, int FailedLogins)> GetSummaryCountsAsync(CancellationToken ct = default)
    {
        var totalLogins = await Query().CountAsync(ct);
        var successfulLogins = await Query().CountAsync(h => h.IsSuccess, ct);
        var failedLogins = totalLogins - successfulLogins;
        return (totalLogins, successfulLogins, failedLogins);
    }
}
