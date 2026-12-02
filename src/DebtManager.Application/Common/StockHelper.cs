using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Common;

/// <summary>
/// Centralized stock mutation and StockHistory recording helpers to prevent duplicated inventory logic.
/// </summary>
public static class StockHelper
{
    public static Task<Dictionary<int, Product>> LoadProductsMapAsync(
        IUnitOfWork uow,
        IEnumerable<int> productIds,
        CancellationToken ct = default)
        => uow.Products.GetByIdsAsync(productIds, ct);

    public static async Task ApplyStockDeltaAsync(
        IUnitOfWork uow,
        Product product,
        string warehouse,
        decimal delta,
        string sourceType,
        string referenceType,
        string referenceId,
        string reason,
        DateTime changeDate,
        DateTime? createdAt = null,
        CancellationToken ct = default)
    {
        var beforeWhStock = product.GetWarehouseStock(warehouse);
        var afterWhStock = beforeWhStock + delta;
        var beforeTotal = product.TotalStock;

        product.SetWarehouseStock(warehouse, afterWhStock);
        var afterTotal = product.TotalStock;
        product.UpdatedAt = DateTime.UtcNow;
        uow.Products.Update(product);

        await uow.StockHistories.AddAsync(new StockHistory
        {
            ProductId = product.Id,
            Warehouse = warehouse,
            SourceType = sourceType,
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            Reason = reason,
            BeforeWarehouseStock = beforeWhStock,
            Delta = delta,
            AfterWarehouseStock = afterWhStock,
            BeforeTotalStock = beforeTotal,
            AfterTotalStock = afterTotal,
            ChangeDate = changeDate,
            CreatedAt = createdAt ?? DateTime.UtcNow
        }, ct);
    }
}
