using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Common;
using DebtManager.Application.DTOs.Customers;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class CustomerService : ICustomerService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public CustomerService(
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

    public async Task<List<CustomerDto>> GetCustomersAsync(string? search = null, CancellationToken ct = default)
    {
        var list = await _uow.Customers.GetListAsync(search, ct);
        return _mapper.Map<List<CustomerDto>>(list);
    }

    public async Task<CustomerPagedResult> GetPagedCustomersAsync(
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

        var paged = await _uow.Customers.GetPagedAsync(search, region, sortBy, page, pageSize, fromDate, toDate, priorityMetrics, ct);
        var customerIds = paged.Items.Select(c => c.Id).ToList();

        var (startDate, endDate) = PriorityMetrics.ParseDateRange(fromDate, toDate);
        var customerExports = await _uow.ExportVouchers.GetActiveForCustomerSummaryAsync(customerIds, startDate, endDate, ct);
        var customerImports = await _uow.ImportVouchers.GetActiveForCustomerSummaryAsync(customerIds, startDate, endDate, ct);
        var customerReceipts = await _uow.Receipts.GetForCustomerSummaryAsync(customerIds, startDate, endDate, ct);
        var customerPayments = await _uow.Payments.GetActiveForCustomerSummaryAsync(customerIds, startDate, endDate, ct);

        var dtos = paged.Items.Select(c =>
        {
            var dto = _mapper.Map<CustomerDto>(c);
            var myExports = customerExports.Where(e => e.PartnerId == c.Id).ToList();
            var myImports = customerImports.Where(im => im.PartnerId == c.Id).ToList();
            dto.TotalExportAmount = myExports.Sum(e => e.Amount);
            dto.TotalImportAmount = myImports.Sum(im => im.Amount);
            dto.TotalReceiptAmount = customerReceipts.Where(r => r.PartnerId == c.Id).Sum(r => r.Amount);
            dto.TotalPaymentAmount = customerPayments.Where(p => p.PartnerId == c.Id).Sum(p => p.Amount);

            foreach (var exp in myExports)
            {
                dto.WarehouseExports[exp.Warehouse] = dto.WarehouseExports.GetValueOrDefault(exp.Warehouse) + exp.Amount;
            }
            foreach (var imp in myImports)
            {
                dto.WarehouseImports[imp.Warehouse] = dto.WarehouseImports.GetValueOrDefault(imp.Warehouse) + imp.Amount;
            }

            return dto;
        }).ToList();

        return new CustomerPagedResult
        {
            Items = dtos,
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize,
            TotalReceivables = paged.TotalReceivables,
            TotalPayables = paged.TotalPayables
        };
    }

    public Task<List<string>> GetRegionsAsync(CancellationToken ct = default)
        => _uow.Customers.GetDistinctRegionsAsync(ct);

    public async Task<CustomerDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var customer = await _uow.Customers.GetByIdWithDebtsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy khách hàng với ID {id}");

        return _mapper.Map<CustomerDto>(customer);
    }

    public async Task<CustomerDto> CreateCustomerAsync(CreateCustomerDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Tên khách hàng không được để trống");
        }

        var code = dto.Code?.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            var maxId = await _uow.Customers.GetMaxIdAsync(ct);
            code = $"KH{(maxId + 1):D5}";
        }

        var customer = new Customer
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
            Notes = dto.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _uow.BeginTransactionAsync(ct);
        try
        {
            await _uow.Customers.AddAsync(customer, ct);
            await _uow.SaveChangesAsync(ct);

            if (dto.InitialDebt != 0)
            {
                var wh = DebtHelper.NormalizeWarehouse(dto.InitialDebtWarehouse);
                await DebtHelper.SetCustomerDebtAsync(_uow, customer.Id, wh, dto.InitialDebt, ct);

                var history = new CustomerDebtHistory
                {
                    CustomerId = customer.Id,
                    Warehouse = wh,
                    SourceType = "init",
                    Reason = "Khởi tạo công nợ ban đầu",
                    BeforeDebt = 0,
                    Delta = dto.InitialDebt,
                    AfterDebt = dto.InitialDebt,
                    CreatedAt = DateTime.UtcNow
                };
                await _uow.CustomerDebtHistories.AddAsync(history, ct);
                await _uow.SaveChangesAsync(ct);
            }

            await _uow.CommitAsync(ct);
        }
        catch
        {
            await _uow.RollbackAsync(ct);
            throw;
        }

        var result = await GetByIdAsync(customer.Id, ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "CREATE",
            "Customer",
            result.Code,
            result.Name,
            $"Tạo mới khách hàng: {result.Name}",
            ct);

        return result;
    }

    public async Task<CustomerDto> UpdateCustomerAsync(int id, UpdateCustomerDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Tên khách hàng không được để trống");
        }

        var customer = await _uow.Customers.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy khách hàng với ID {id}");

        customer.Name = dto.Name.Trim();
        customer.ContactName = dto.ContactName?.Trim();
        customer.PhonesJson = dto.PhonesJson?.Trim();
        customer.Email = dto.Email?.Trim();
        customer.AddressesJson = dto.AddressesJson?.Trim();
        customer.Region = dto.Region?.Trim();
        customer.CreditLimit = dto.CreditLimit;
        customer.Notes = dto.Notes?.Trim();
        customer.UpdatedAt = DateTime.UtcNow;

        _uow.Customers.Update(customer);
        await _uow.SaveChangesAsync(ct);

        var result = await GetByIdAsync(customer.Id, ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "UPDATE",
            "Customer",
            result.Code,
            result.Name,
            $"Cập nhật thông tin khách hàng: {result.Name}",
            ct);

        return result;
    }

    public async Task<List<CustomerDebtHistoryDto>> GetDebtHistoryAsync(int customerId, string? month = null, string? fromDate = null, string? toDate = null, string? warehouse = null, CancellationToken ct = default)
    {
        var customerExists = await _uow.Customers.ExistsAsync(customerId, ct);
        if (!customerExists)
        {
            throw new NotFoundException($"Không tìm thấy khách hàng với ID {customerId}");
        }

        var list = await _uow.CustomerDebtHistories.GetByCustomerIdAsync(customerId, month, fromDate, toDate, warehouse, ct);
        return _mapper.Map<List<CustomerDebtHistoryDto>>(list);
    }

    public async Task<bool> AdjustDebtAsync(int customerId, CustomerDebtAdjustDto dto, CancellationToken ct = default)
    {
        var customer = await _uow.Customers.GetByIdAsync(customerId, ct)
            ?? throw new NotFoundException($"Không tìm thấy khách hàng với ID {customerId}");

        var wh = DebtHelper.NormalizeWarehouse(dto.Warehouse);

        decimal delta;
        decimal beforeTotalDebt, afterTotalDebt;

        if (dto.NewDebt.HasValue)
        {
            var res = await DebtHelper.SetCustomerDebtAsync(_uow, customerId, wh, dto.NewDebt.Value, ct);
            delta = res.Delta;
            beforeTotalDebt = res.BeforeTotalDebt;
            afterTotalDebt = res.AfterTotalDebt;
        }
        else
        {
            delta = dto.Delta.GetValueOrDefault();
            var res = await DebtHelper.ApplyCustomerDebtAsync(_uow, customerId, wh, delta, ct);
            beforeTotalDebt = res.BeforeTotalDebt;
            afterTotalDebt = res.AfterTotalDebt;
        }

        var history = new CustomerDebtHistory
        {
            CustomerId = customer.Id,
            Warehouse = wh,
            SourceType = DomainConstants.SourceTypes.ManualAdjustment,
            Reason = dto.Reason ?? $"Điều chỉnh công nợ khách hàng ({wh})",
            Note = dto.Note,
            BeforeDebt = beforeTotalDebt,
            Delta = delta,
            AfterDebt = afterTotalDebt,
            CreatedAt = DateTime.UtcNow
        };

        await _uow.CustomerDebtHistories.AddAsync(history, ct);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "ADJUST_DEBT",
            "Customer",
            customer.Code,
            customer.Name,
            $"Điều chỉnh công nợ: {(delta > 0 ? "+" : "")}{delta:N0}₫. Lý do: {history.Reason}",
            ct);

        return true;
    }

    public Task<EntityLedgerResponseDto> GetLedgerAsync(int customerId, string? warehouse = null, string? month = null, string? fromDate = null, string? toDate = null, CancellationToken ct = default) =>
        Ledgers.EntityLedgerService.GetCustomerLedgerAsync(_uow, customerId, warehouse, month, fromDate, toDate, ct);
}
