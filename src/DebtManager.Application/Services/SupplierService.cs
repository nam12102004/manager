using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Common;
using DebtManager.Application.DTOs.Suppliers;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class SupplierService : ISupplierService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public SupplierService(
        IUnitOfWork uow,
        IMapper mapper,
        IAuditService auditService,
        ICurrentUserService currentUser)
    {
        _uow = uow;
        _mapper = mapper;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<List<SupplierDto>> GetSuppliersAsync(string? search = null, CancellationToken ct = default)
    {
        var list = await _uow.Suppliers.GetListAsync(search, ct);
        return _mapper.Map<List<SupplierDto>>(list);
    }

    public async Task<SupplierPagedResult> GetPagedSuppliersAsync(
        string? search = null,
        string? region = null,
        string? sortBy = null,
        int page = 1,
        int pageSize = 15,
        string? fromDate = null,
        string? toDate = null,
        string? priorityMetrics = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = pageSize > 0 ? pageSize : 15;

        var paged = await _uow.Suppliers.GetPagedAsync(search, region, sortBy, page, pageSize, fromDate, toDate, priorityMetrics, ct);
        var supplierIds = paged.Items.Select(s => s.Id).ToList();

        var (startDate, endDate) = PriorityMetrics.ParseDateRange(fromDate, toDate);
        var supplierImports = await _uow.ImportVouchers.GetActiveForSupplierSummaryAsync(supplierIds, startDate, endDate, ct);
        var supplierExports = await _uow.ExportVouchers.GetActiveForSupplierSummaryAsync(supplierIds, startDate, endDate, ct);
        var supplierPayments = await _uow.Payments.GetActiveForSupplierSummaryAsync(supplierIds, startDate, endDate, ct);
        var supplierReceipts = await _uow.Receipts.GetForSupplierSummaryAsync(supplierIds, startDate, endDate, ct);

        var dtos = paged.Items.Select(s =>
        {
            var dto = _mapper.Map<SupplierDto>(s);
            var myImports = supplierImports.Where(im => im.PartnerId == s.Id).ToList();
            var myExports = supplierExports.Where(ex => ex.PartnerId == s.Id).ToList();
            dto.TotalImportAmount = myImports.Sum(im => im.Amount);
            dto.TotalExportAmount = myExports.Sum(ex => ex.Amount);
            dto.TotalPaymentAmount = supplierPayments.Where(p => p.PartnerId == s.Id).Sum(p => p.Amount);
            dto.TotalReceiptAmount = supplierReceipts.Where(r => r.PartnerId == s.Id).Sum(r => r.Amount);

            foreach (var imp in myImports)
            {
                dto.WarehouseImports[imp.Warehouse] = dto.WarehouseImports.GetValueOrDefault(imp.Warehouse) + imp.Amount;
            }
            foreach (var exp in myExports)
            {
                dto.WarehouseExports[exp.Warehouse] = dto.WarehouseExports.GetValueOrDefault(exp.Warehouse) + exp.Amount;
            }

            return dto;
        }).ToList();

        return new SupplierPagedResult
        {
            Items = dtos,
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize,
            TotalPayables = paged.TotalPayables,
            TotalPrepaid = paged.TotalPrepaid
        };
    }

    public Task<List<string>> GetRegionsAsync(CancellationToken ct = default)
        => _uow.Suppliers.GetDistinctRegionsAsync(ct);

    public async Task<SupplierDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var supplier = await _uow.Suppliers.GetByIdWithDebtsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {id}");

        return _mapper.Map<SupplierDto>(supplier);
    }

    public async Task<SupplierDto> CreateSupplierAsync(CreateSupplierDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Tên nhà cung cấp không được để trống");
        }

        var code = string.IsNullOrWhiteSpace(dto.Code)
            ? $"NCC{(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 1000000):D6}"
            : dto.Code.Trim();

        var supplier = new Supplier
        {
            Code = code,
            Name = dto.Name.Trim(),
            ContactName = dto.ContactName?.Trim(),
            PhonesJson = dto.PhonesJson?.Trim(),
            Email = dto.Email?.Trim(),
            AddressesJson = dto.AddressesJson?.Trim(),
            Region = dto.Region?.Trim(),
            CreditLimit = dto.CreditLimit,
            Debt = 0,
            BankAccount = dto.BankAccount?.Trim(),
            TaxNumber = dto.TaxNumber?.Trim(),
            Notes = dto.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _uow.BeginTransactionAsync(ct);
        try
        {
            await _uow.Suppliers.AddAsync(supplier, ct);
            await _uow.SaveChangesAsync(ct);

            if (dto.InitialDebt != 0)
            {
                var wh = DebtHelper.NormalizeWarehouse(dto.InitialDebtWarehouse);
                await DebtHelper.SetSupplierDebtAsync(_uow, supplier.Id, wh, dto.InitialDebt, ct);

                var history = new SupplierDebtHistory
                {
                    SupplierId = supplier.Id,
                    Warehouse = wh,
                    SourceType = "init",
                    Reason = "Khởi tạo công nợ ban đầu",
                    BeforeDebt = 0,
                    Delta = dto.InitialDebt,
                    AfterDebt = dto.InitialDebt,
                    CreatedAt = DateTime.UtcNow
                };
                await _uow.SupplierDebtHistories.AddAsync(history, ct);
                await _uow.SaveChangesAsync(ct);
            }

            await _uow.CommitAsync(ct);
        }
        catch
        {
            await _uow.RollbackAsync(ct);
            throw;
        }

        var result = await GetByIdAsync(supplier.Id, ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "CREATE",
            "Supplier",
            result.Code,
            result.Name,
            $"Thêm nhà cung cấp mới: {result.Name} (Mã: {result.Code})",
            ct);

        return result;
    }

    public async Task<SupplierDto> UpdateSupplierAsync(int id, UpdateSupplierDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Tên nhà cung cấp không được để trống");
        }

        var supplier = await _uow.Suppliers.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {id}");

        supplier.Name = dto.Name.Trim();
        supplier.ContactName = dto.ContactName?.Trim();
        supplier.PhonesJson = dto.PhonesJson?.Trim();
        supplier.Email = dto.Email?.Trim();
        supplier.AddressesJson = dto.AddressesJson?.Trim();
        supplier.Region = dto.Region?.Trim();
        supplier.CreditLimit = dto.CreditLimit;
        supplier.BankAccount = dto.BankAccount?.Trim();
        supplier.TaxNumber = dto.TaxNumber?.Trim();
        supplier.Notes = dto.Notes?.Trim();
        supplier.UpdatedAt = DateTime.UtcNow;

        _uow.Suppliers.Update(supplier);
        await _uow.SaveChangesAsync(ct);

        var result = await GetByIdAsync(supplier.Id, ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "UPDATE",
            "Supplier",
            result.Code,
            result.Name,
            $"Cập nhật thông tin nhà cung cấp: {result.Name}",
            ct);

        return result;
    }

    public async Task<List<SupplierDebtHistoryDto>> GetDebtHistoryAsync(int supplierId, string? month = null, string? fromDate = null, string? toDate = null, string? warehouse = null, CancellationToken ct = default)
    {
        var supplierExists = await _uow.Suppliers.ExistsAsync(supplierId, ct);
        if (!supplierExists)
        {
            throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {supplierId}");
        }

        var list = await _uow.SupplierDebtHistories.GetBySupplierIdAsync(supplierId, month, fromDate, toDate, warehouse, ct);
        return _mapper.Map<List<SupplierDebtHistoryDto>>(list);
    }

    public async Task<bool> AdjustDebtAsync(int supplierId, SupplierDebtAdjustDto dto, CancellationToken ct = default)
    {
        var supplier = await _uow.Suppliers.GetByIdAsync(supplierId, ct)
            ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {supplierId}");

        var wh = DebtHelper.NormalizeWarehouse(dto.Warehouse);

        decimal delta;
        decimal beforeTotalDebt, afterTotalDebt;

        if (dto.NewDebt.HasValue)
        {
            var res = await DebtHelper.SetSupplierDebtAsync(_uow, supplierId, wh, dto.NewDebt.Value, ct);
            delta = res.Delta;
            beforeTotalDebt = res.BeforeTotalDebt;
            afterTotalDebt = res.AfterTotalDebt;
        }
        else
        {
            delta = dto.Delta.GetValueOrDefault();
            var res = await DebtHelper.ApplySupplierDebtAsync(_uow, supplierId, wh, delta, ct);
            beforeTotalDebt = res.BeforeTotalDebt;
            afterTotalDebt = res.AfterTotalDebt;
        }

        var history = new SupplierDebtHistory
        {
            SupplierId = supplier.Id,
            Warehouse = wh,
            SourceType = DomainConstants.SourceTypes.ManualAdjustment,
            Reason = dto.Reason ?? $"Điều chỉnh công nợ nhà cung cấp ({wh})",
            Note = dto.Note,
            BeforeDebt = beforeTotalDebt,
            Delta = delta,
            AfterDebt = afterTotalDebt,
            CreatedAt = DateTime.UtcNow
        };

        await _uow.SupplierDebtHistories.AddAsync(history, ct);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "ADJUST_DEBT",
            "Supplier",
            supplier.Code,
            supplier.Name,
            $"Điều chỉnh công nợ NCC: {(delta > 0 ? "+" : "")}{delta:N0}₫. Lý do: {history.Reason}",
            ct);

        return true;
    }

    public Task<EntityLedgerResponseDto> GetLedgerAsync(int supplierId, string? warehouse = null, string? month = null, string? fromDate = null, string? toDate = null, CancellationToken ct = default) =>
        Ledgers.EntityLedgerService.GetSupplierLedgerAsync(_uow, supplierId, warehouse, month, fromDate, toDate, ct);
}
