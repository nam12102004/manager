using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface ICustomerWarehouseDebtRepository : IRepository<CustomerWarehouseDebt>
{
    Task<CustomerWarehouseDebt?> GetByCustomerAndWarehouseAsync(int customerId, string warehouse, CancellationToken ct = default);
}
