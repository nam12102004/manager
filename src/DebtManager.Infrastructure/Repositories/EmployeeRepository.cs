using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class EmployeeRepository : Repository<Employee>, IEmployeeRepository
{
    public EmployeeRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<Employee>> GetListAsync(string? search = null, CancellationToken ct = default)
    {
        var query = Query().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(e =>
                e.Name.ToLower().Contains(s) ||
                (e.Phone != null && e.Phone.ToLower().Contains(s)) ||
                (e.Notes != null && e.Notes.ToLower().Contains(s)));
        }

        return await query
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .ToListAsync(ct);
    }

    public async Task<List<Employee>> GetAllOrderedByNameAsync(CancellationToken ct = default)
    {
        return await Query()
            .AsNoTracking()
            .OrderBy(e => e.Name)
            .ToListAsync(ct);
    }

    public async Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default)
    {
        var normalized = name.Trim().ToLower();
        return await Query().AnyAsync(e => e.Name.ToLower() == normalized, ct);
    }
}
