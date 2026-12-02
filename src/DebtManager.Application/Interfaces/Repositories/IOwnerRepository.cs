using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IOwnerRepository : IRepository<Owner>
{
    Task<Owner?> GetFirstAsync(CancellationToken ct = default);
}
