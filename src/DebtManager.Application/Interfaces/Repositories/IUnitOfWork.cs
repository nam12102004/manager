namespace DebtManager.Application.Interfaces.Repositories;

public interface IUnitOfWork : IDisposable, IAsyncDisposable
{
    IUserRepository Users { get; }
    ICustomerRepository Customers { get; }
    ICustomerWarehouseDebtRepository CustomerWarehouseDebts { get; }
    ISupplierRepository Suppliers { get; }
    ISupplierWarehouseDebtRepository SupplierWarehouseDebts { get; }
    IEmployeeRepository Employees { get; }
    IProductRepository Products { get; }
    IProductUnitRepository ProductUnits { get; }
    IStockHistoryRepository StockHistories { get; }
    ICustomerDebtHistoryRepository CustomerDebtHistories { get; }
    ISupplierDebtHistoryRepository SupplierDebtHistories { get; }
    IExportVoucherRepository ExportVouchers { get; }
    IExportVoucherItemRepository ExportVoucherItems { get; }
    IImportVoucherRepository ImportVouchers { get; }
    IImportVoucherItemRepository ImportVoucherItems { get; }
    IReceiptRepository Receipts { get; }
    IPaymentRepository Payments { get; }
    IOwnerRepository Owners { get; }
    IAuditLogRepository AuditLogs { get; }
    ILoginHistoryRepository LoginHistories { get; }

    IRepository<T> Repository<T>() where T : class;

    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}
