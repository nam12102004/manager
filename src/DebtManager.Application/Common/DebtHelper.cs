using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Common;

public static class DebtHelper
{
    public static string NormalizeWarehouse(string? warehouse)
    {
        if (string.IsNullOrWhiteSpace(warehouse) || warehouse.Equals("all", StringComparison.OrdinalIgnoreCase) || warehouse.Equals("overview", StringComparison.OrdinalIgnoreCase))
        {
            return "warehouse1";
        }
        return warehouse.Trim().ToLowerInvariant();
    }

    public static DateTime NormalizeVoucherDate(DateTime? requestedDate, DateTime fallback)
    {
        var fb = fallback.Kind switch
        {
            DateTimeKind.Utc => fallback,
            DateTimeKind.Local => fallback.ToUniversalTime(),
            _ => DateTime.SpecifyKind(fallback, DateTimeKind.Utc)
        };

        if (!requestedDate.HasValue) return fb;

        var dt = requestedDate.Value;
        if (dt.TimeOfDay == TimeSpan.Zero)
        {
            return DateTime.SpecifyKind(dt.Date.Add(DateTime.UtcNow.TimeOfDay), DateTimeKind.Utc);
        }

        return dt.Kind switch
        {
            DateTimeKind.Utc => dt,
            DateTimeKind.Local => dt.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
        };
    }

    public static async Task<(decimal BeforeTotalDebt, decimal AfterTotalDebt, decimal BeforeWhDebt, decimal AfterWhDebt)>
        ApplyCustomerDebtAsync(IUnitOfWork uow, int customerId, string? warehouse, decimal delta, CancellationToken ct = default)
    {
        var customer = await uow.Customers.GetByIdAsync(customerId, ct)
            ?? throw new NotFoundException($"Không tìm thấy khách hàng ID {customerId}");

        var wh = NormalizeWarehouse(warehouse);
        var whDebt = await uow.CustomerWarehouseDebts.GetByCustomerAndWarehouseAsync(customerId, wh, ct);

        decimal beforeWh = 0;
        if (whDebt == null)
        {
            whDebt = new CustomerWarehouseDebt
            {
                CustomerId = customerId,
                Warehouse = wh,
                Debt = delta,
                UpdatedAt = DateTime.UtcNow
            };
            await uow.CustomerWarehouseDebts.AddAsync(whDebt, ct);
        }
        else
        {
            beforeWh = whDebt.Debt;
            whDebt.Debt += delta;
            whDebt.UpdatedAt = DateTime.UtcNow;
            if (whDebt.Id != 0) uow.CustomerWarehouseDebts.Update(whDebt);
        }

        decimal beforeTotal = customer.Debt;
        customer.Debt += delta;
        customer.UpdatedAt = DateTime.UtcNow;
        uow.Customers.Update(customer);

        return (beforeTotal, customer.Debt, beforeWh, whDebt.Debt);
    }

    public static async Task<(decimal Delta, decimal BeforeTotalDebt, decimal AfterTotalDebt, decimal BeforeWhDebt, decimal AfterWhDebt)>
        SetCustomerDebtAsync(IUnitOfWork uow, int customerId, string? warehouse, decimal targetWarehouseDebt, CancellationToken ct = default)
    {
        var customer = await uow.Customers.GetByIdAsync(customerId, ct)
            ?? throw new NotFoundException($"Không tìm thấy khách hàng ID {customerId}");

        var wh = NormalizeWarehouse(warehouse);
        var whDebt = await uow.CustomerWarehouseDebts.GetByCustomerAndWarehouseAsync(customerId, wh, ct);

        decimal beforeWh = 0;
        decimal delta;

        if (whDebt == null)
        {
            delta = targetWarehouseDebt;
            whDebt = new CustomerWarehouseDebt
            {
                CustomerId = customerId,
                Warehouse = wh,
                Debt = targetWarehouseDebt,
                UpdatedAt = DateTime.UtcNow
            };
            await uow.CustomerWarehouseDebts.AddAsync(whDebt, ct);
        }
        else
        {
            beforeWh = whDebt.Debt;
            delta = targetWarehouseDebt - beforeWh;
            whDebt.Debt = targetWarehouseDebt;
            whDebt.UpdatedAt = DateTime.UtcNow;
            if (whDebt.Id != 0) uow.CustomerWarehouseDebts.Update(whDebt);
        }

        decimal beforeTotal = customer.Debt;
        customer.Debt += delta;
        customer.UpdatedAt = DateTime.UtcNow;
        uow.Customers.Update(customer);

        return (delta, beforeTotal, customer.Debt, beforeWh, whDebt.Debt);
    }

    public static async Task<(decimal BeforeTotalDebt, decimal AfterTotalDebt, decimal BeforeWhDebt, decimal AfterWhDebt)>
        ApplySupplierDebtAsync(IUnitOfWork uow, int supplierId, string? warehouse, decimal delta, CancellationToken ct = default)
    {
        var supplier = await uow.Suppliers.GetByIdAsync(supplierId, ct)
            ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp ID {supplierId}");

        var wh = NormalizeWarehouse(warehouse);
        var whDebt = await uow.SupplierWarehouseDebts.GetBySupplierAndWarehouseAsync(supplierId, wh, ct);

        decimal beforeWh = 0;
        if (whDebt == null)
        {
            whDebt = new SupplierWarehouseDebt
            {
                SupplierId = supplierId,
                Warehouse = wh,
                Debt = delta,
                UpdatedAt = DateTime.UtcNow
            };
            await uow.SupplierWarehouseDebts.AddAsync(whDebt, ct);
        }
        else
        {
            beforeWh = whDebt.Debt;
            whDebt.Debt += delta;
            whDebt.UpdatedAt = DateTime.UtcNow;
            if (whDebt.Id != 0) uow.SupplierWarehouseDebts.Update(whDebt);
        }

        decimal beforeTotal = supplier.Debt;
        supplier.Debt += delta;
        supplier.UpdatedAt = DateTime.UtcNow;
        uow.Suppliers.Update(supplier);

        return (beforeTotal, supplier.Debt, beforeWh, whDebt.Debt);
    }

    public static async Task<(decimal Delta, decimal BeforeTotalDebt, decimal AfterTotalDebt, decimal BeforeWhDebt, decimal AfterWhDebt)>
        SetSupplierDebtAsync(IUnitOfWork uow, int supplierId, string? warehouse, decimal targetWarehouseDebt, CancellationToken ct = default)
    {
        var supplier = await uow.Suppliers.GetByIdAsync(supplierId, ct)
            ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp ID {supplierId}");

        var wh = NormalizeWarehouse(warehouse);
        var whDebt = await uow.SupplierWarehouseDebts.GetBySupplierAndWarehouseAsync(supplierId, wh, ct);

        decimal beforeWh = 0;
        decimal delta;

        if (whDebt == null)
        {
            delta = targetWarehouseDebt;
            whDebt = new SupplierWarehouseDebt
            {
                SupplierId = supplierId,
                Warehouse = wh,
                Debt = targetWarehouseDebt,
                UpdatedAt = DateTime.UtcNow
            };
            await uow.SupplierWarehouseDebts.AddAsync(whDebt, ct);
        }
        else
        {
            beforeWh = whDebt.Debt;
            delta = targetWarehouseDebt - beforeWh;
            whDebt.Debt = targetWarehouseDebt;
            whDebt.UpdatedAt = DateTime.UtcNow;
            if (whDebt.Id != 0) uow.SupplierWarehouseDebts.Update(whDebt);
        }

        decimal beforeTotal = supplier.Debt;
        supplier.Debt += delta;
        supplier.UpdatedAt = DateTime.UtcNow;
        uow.Suppliers.Update(supplier);

        return (delta, beforeTotal, supplier.Debt, beforeWh, whDebt.Debt);
    }

    public static async Task RecordCustomerDebtChangeAsync(
        IUnitOfWork uow,
        int customerId,
        string? warehouse,
        decimal delta,
        string sourceType,
        string referenceType,
        string referenceId,
        string reason,
        DateTime? createdAt = null,
        CancellationToken ct = default)
    {
        var (beforeTotalDebt, afterTotalDebt, _, _) =
            await ApplyCustomerDebtAsync(uow, customerId, warehouse, delta, ct);

        await uow.CustomerDebtHistories.AddAsync(new CustomerDebtHistory
        {
            CustomerId = customerId,
            Warehouse = NormalizeWarehouse(warehouse),
            SourceType = sourceType,
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            Reason = reason,
            BeforeDebt = beforeTotalDebt,
            Delta = delta,
            AfterDebt = afterTotalDebt,
            CreatedAt = createdAt ?? DateTime.UtcNow
        }, ct);
    }

    public static async Task RecordSupplierDebtChangeAsync(
        IUnitOfWork uow,
        int supplierId,
        string? warehouse,
        decimal delta,
        string sourceType,
        string referenceType,
        string referenceId,
        string reason,
        DateTime? createdAt = null,
        CancellationToken ct = default)
    {
        var (beforeTotalDebt, afterTotalDebt, _, _) =
            await ApplySupplierDebtAsync(uow, supplierId, warehouse, delta, ct);

        await uow.SupplierDebtHistories.AddAsync(new SupplierDebtHistory
        {
            SupplierId = supplierId,
            Warehouse = NormalizeWarehouse(warehouse),
            SourceType = sourceType,
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            Reason = reason,
            BeforeDebt = beforeTotalDebt,
            Delta = delta,
            AfterDebt = afterTotalDebt,
            CreatedAt = createdAt ?? DateTime.UtcNow
        }, ct);
    }

    public static async Task RecordPartnerDebtChangeAsync(
        IUnitOfWork uow,
        bool isSupplier,
        int? customerId,
        int? supplierId,
        string? warehouse,
        decimal delta,
        string sourceType,
        string referenceType,
        string referenceId,
        string reason,
        DateTime? createdAt = null,
        CancellationToken ct = default)
    {
        if (isSupplier && supplierId.HasValue)
        {
            await RecordSupplierDebtChangeAsync(
                uow, supplierId.Value, warehouse, delta,
                sourceType, referenceType, referenceId, reason, createdAt, ct);
        }
        else if (!isSupplier && customerId.HasValue)
        {
            await RecordCustomerDebtChangeAsync(
                uow, customerId.Value, warehouse, delta,
                sourceType, referenceType, referenceId, reason, createdAt, ct);
        }
    }
}
