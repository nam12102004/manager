using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IUserRepository : IRepository<User>
{
    Task<List<User>> GetAllOrderedDescAsync(CancellationToken ct = default);
    Task<PagedListModel<User>> GetPagedAsync(string? search, int page, int pageSize, CancellationToken ct = default);
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default);
    Task<bool> ExistsByUsernameAsync(string username, CancellationToken ct = default);
    Task<int> CountAsync(CancellationToken ct = default);
}
