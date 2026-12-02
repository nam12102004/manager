using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class UserRepository : Repository<User>, IUserRepository
{
    public UserRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<User>> GetAllOrderedDescAsync(CancellationToken ct = default)
    {
        return await Query()
            .OrderByDescending(u => u.Id)
            .ToListAsync(ct);
    }

    public async Task<PagedListModel<User>> GetPagedAsync(string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Query().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(u => u.Username.ToLower().Contains(s) || u.Role.ToLower().Contains(s));
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(u => u.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedListModel<User>
        {
            Items = items,
            TotalCount = totalCount
        };
    }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        var normalized = username.Trim().ToLower();
        return await Query().FirstOrDefaultAsync(u => u.Username.ToLower() == normalized, ct);
    }

    public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken ct = default)
    {
        var normalized = username.Trim().ToLower();
        return await Query().AnyAsync(u => u.Username.ToLower() == normalized, ct);
    }

    public Task<int> CountAsync(CancellationToken ct = default)
        => Query().CountAsync(ct);
}
