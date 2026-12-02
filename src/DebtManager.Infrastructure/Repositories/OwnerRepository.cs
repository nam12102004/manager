using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class OwnerRepository : Repository<Owner>, IOwnerRepository
{
    public OwnerRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<Owner?> GetFirstAsync(CancellationToken ct = default)
        => await Query().FirstOrDefaultAsync(ct);
}
