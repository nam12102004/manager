using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class CustomerWarehouseDebtRepository : Repository<CustomerWarehouseDebt>, ICustomerWarehouseDebtRepository
{
    public CustomerWarehouseDebtRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<CustomerWarehouseDebt?> GetByCustomerAndWarehouseAsync(
        int customerId,
        string warehouse,
        CancellationToken ct = default)
    {
        var wh = warehouse.Trim().ToLower();
        var local = _dbSet.Local.FirstOrDefault(w => w.CustomerId == customerId && w.Warehouse.Equals(wh, StringComparison.OrdinalIgnoreCase));
        if (local != null) return local;

        return await Query()
            .FirstOrDefaultAsync(w => w.CustomerId == customerId && w.Warehouse.ToLower() == wh, ct);
    }
}
