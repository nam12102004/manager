using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IEmployeeRepository : IRepository<Employee>
{
    Task<List<Employee>> GetListAsync(string? search = null, CancellationToken ct = default);
    Task<List<Employee>> GetAllOrderedByNameAsync(CancellationToken ct = default);
    Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default);
}
