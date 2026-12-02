using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Storage;

namespace DebtManager.Infrastructure.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly DebtManagerDbContext _context;
    private IDbContextTransaction? _transaction;
    private int _transactionDepth = 0;
    private readonly Dictionary<Type, object> _repositories = new();

    public UnitOfWork(DebtManagerDbContext context)
    {
        _context = context;
        Users = new UserRepository(_context);
        Customers = new CustomerRepository(_context);
        CustomerWarehouseDebts = new CustomerWarehouseDebtRepository(_context);
        Suppliers = new SupplierRepository(_context);
        SupplierWarehouseDebts = new SupplierWarehouseDebtRepository(_context);
        Employees = new EmployeeRepository(_context);
        Products = new ProductRepository(_context);
        ProductUnits = new ProductUnitRepository(_context);
        StockHistories = new StockHistoryRepository(_context);
        CustomerDebtHistories = new CustomerDebtHistoryRepository(_context);
        SupplierDebtHistories = new SupplierDebtHistoryRepository(_context);
        ExportVouchers = new ExportVoucherRepository(_context);
        ExportVoucherItems = new ExportVoucherItemRepository(_context);
        ImportVouchers = new ImportVoucherRepository(_context);
        ImportVoucherItems = new ImportVoucherItemRepository(_context);
        Receipts = new ReceiptRepository(_context);
        Payments = new PaymentRepository(_context);
        Owners = new OwnerRepository(_context);
        AuditLogs = new AuditLogRepository(_context);
        LoginHistories = new LoginHistoryRepository(_context);
    }

    public IUserRepository Users { get; }
    public ICustomerRepository Customers { get; }
    public ICustomerWarehouseDebtRepository CustomerWarehouseDebts { get; }
    public ISupplierRepository Suppliers { get; }
    public ISupplierWarehouseDebtRepository SupplierWarehouseDebts { get; }
    public IEmployeeRepository Employees { get; }
    public IProductRepository Products { get; }
    public IProductUnitRepository ProductUnits { get; }
    public IStockHistoryRepository StockHistories { get; }
    public ICustomerDebtHistoryRepository CustomerDebtHistories { get; }
    public ISupplierDebtHistoryRepository SupplierDebtHistories { get; }
    public IExportVoucherRepository ExportVouchers { get; }
    public IExportVoucherItemRepository ExportVoucherItems { get; }
    public IImportVoucherRepository ImportVouchers { get; }
    public IImportVoucherItemRepository ImportVoucherItems { get; }
    public IReceiptRepository Receipts { get; }
    public IPaymentRepository Payments { get; }
    public IOwnerRepository Owners { get; }
    public IAuditLogRepository AuditLogs { get; }
    public ILoginHistoryRepository LoginHistories { get; }

    public IRepository<T> Repository<T>() where T : class
    {
        var type = typeof(T);
        if (!_repositories.TryGetValue(type, out var repo))
        {
            repo = new Repository<T>(_context);
            _repositories[type] = repo;
        }
        return (IRepository<T>)repo;
    }

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        return await _context.SaveChangesAsync(ct);
    }

    public async Task BeginTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction == null && _context.Database.CurrentTransaction == null)
        {
            _transaction = await _context.Database.BeginTransactionAsync(ct);
        }
        _transactionDepth++;
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_transactionDepth > 0)
        {
            _transactionDepth--;
        }

        if (_transactionDepth == 0 && _transaction != null)
        {
            await _transaction.CommitAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        _transactionDepth = 0;
        if (_transaction != null)
        {
            await _transaction.RollbackAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _context.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction != null)
        {
            await _transaction.DisposeAsync();
        }
        await _context.DisposeAsync();
    }
}
