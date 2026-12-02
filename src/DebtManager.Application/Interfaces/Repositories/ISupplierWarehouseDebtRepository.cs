using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface ISupplierWarehouseDebtRepository : IRepository<SupplierWarehouseDebt>
{
    Task<SupplierWarehouseDebt?> GetBySupplierAndWarehouseAsync(int supplierId, string warehouse, CancellationToken ct = default);
}
