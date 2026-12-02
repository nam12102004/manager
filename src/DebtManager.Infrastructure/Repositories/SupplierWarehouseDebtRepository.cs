using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class SupplierWarehouseDebtRepository : Repository<SupplierWarehouseDebt>, ISupplierWarehouseDebtRepository
{
    public SupplierWarehouseDebtRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<SupplierWarehouseDebt?> GetBySupplierAndWarehouseAsync(
        int supplierId,
        string warehouse,
        CancellationToken ct = default)
    {
        var wh = warehouse.Trim().ToLower();
        var local = _dbSet.Local.FirstOrDefault(w => w.SupplierId == supplierId && w.Warehouse.Equals(wh, StringComparison.OrdinalIgnoreCase));
        if (local != null) return local;

        return await Query()
            .FirstOrDefaultAsync(w => w.SupplierId == supplierId && w.Warehouse.ToLower() == wh, ct);
    }
}
