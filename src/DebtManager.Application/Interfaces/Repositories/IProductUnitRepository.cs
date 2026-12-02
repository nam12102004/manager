using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IProductUnitRepository : IRepository<ProductUnit>
{
    Task<List<ProductUnit>> GetByProductIdAsync(int productId, CancellationToken ct = default);
}
