using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DebtManager.Infrastructure.Repositories;

public class ProductUnitRepository : Repository<ProductUnit>, IProductUnitRepository
{
    public ProductUnitRepository(DebtManagerDbContext context) : base(context) { }

    public async Task<List<ProductUnit>> GetByProductIdAsync(int productId, CancellationToken ct = default)
    {
        return await Query()
            .Where(u => u.ProductId == productId)
            .ToListAsync(ct);
    }
}
