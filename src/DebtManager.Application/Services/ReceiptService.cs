using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Receipts;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class ReceiptService : IReceiptService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public ReceiptService(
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

    public async Task<List<ReceiptDto>> GetReceiptsAsync(
        int? customerId = null,
        int? supplierId = null,
        string? search = null,
        string? month = null,
        string? date = null,
        string? fromDate = null,
        string? toDate = null,
        string? warehouse = null,
        CancellationToken ct = default)
    {
        var list = await _uow.Receipts.GetListAsync(customerId, supplierId, search, month, date, fromDate, toDate, warehouse, ct);
        return _mapper.Map<List<ReceiptDto>>(list);
    }

    public async Task<ReceiptPagedResult> GetPagedReceiptsAsync(
        int? customerId = null,
        int? supplierId = null,
        string? search = null,
        string? month = null,
        string? date = null,
        string? fromDate = null,
        string? toDate = null,
        string? warehouse = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = pageSize > 0 ? pageSize : 15;

        var paged = await _uow.Receipts.GetPagedAsync(customerId, supplierId, search, month, date, fromDate, toDate, warehouse, page, pageSize, ct);

        return new ReceiptPagedResult
        {
            Items = _mapper.Map<List<ReceiptDto>>(paged.Items),
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize,
            TotalAmount = paged.TotalAmount
        };
    }

    public async Task<ReceiptDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        var receipt = await _uow.Receipts.GetByIdWithPartnersAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu thu có ID {id}");

        return _mapper.Map<ReceiptDto>(receipt);
    }

    public async Task<ReceiptDto> CreateReceiptAsync(CreateReceiptDto dto, CancellationToken ct = default)
    {
        if (dto.Amount <= 0)
        {
            throw new ValidationException("Số tiền thu phải lớn hơn 0");
        }
        if (!dto.CustomerId.HasValue && !dto.SupplierId.HasValue)
        {
            throw new ValidationException("Vui lòng chọn đối tác nộp tiền (khách hàng hoặc nhà cung cấp)");
        }
        if (dto.CustomerId.HasValue && dto.SupplierId.HasValue)
        {
            throw new ValidationException("Phiếu thu chỉ được gắn với một đối tác duy nhất");
        }

        Receipt receipt;
        await _uow.BeginTransactionAsync(ct);
        try
        {
            var receiptNumber = $"PT{(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 100000000):D8}";
            var warehouse = DebtHelper.NormalizeWarehouse(dto.Warehouse);

            receipt = new Receipt
            {
                ReceiptNumber = receiptNumber,
                Date = DebtHelper.NormalizeVoucherDate(dto.Date, DateTime.UtcNow),
                Warehouse = warehouse,
                CustomerId = dto.CustomerId,
                SupplierId = dto.SupplierId,
                Amount = dto.Amount,
                Method = dto.Method,
                RelatedVoucherType = dto.RelatedVoucherType,
                RelatedVoucherId = dto.RelatedVoucherId,
                Notes = dto.Notes?.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            if (dto.CustomerId.HasValue)
            {
                var customer = await _uow.Customers.GetByIdAsync(dto.CustomerId.Value, ct)
                    ?? throw new NotFoundException($"Không tìm thấy khách hàng với ID {dto.CustomerId.Value}");
                receipt.Customer = customer;

                var (beforeTotalDebt, afterTotalDebt, _, _) =
                    await DebtHelper.ApplyCustomerDebtAsync(_uow, customer.Id, warehouse, -dto.Amount, ct);

                await _uow.CustomerDebtHistories.AddAsync(new CustomerDebtHistory
                {
                    CustomerId = customer.Id,
                    Warehouse = warehouse,
                    SourceType = DomainConstants.SourceTypes.Receipt,
                    ReferenceType = DomainConstants.ReferenceTypes.Receipt,
                    ReferenceId = receiptNumber,
                    Reason = $"Thu tiền khách theo phiếu {receiptNumber}",
                    BeforeDebt = beforeTotalDebt,
                    Delta = -dto.Amount,
                    AfterDebt = afterTotalDebt,
                    CreatedAt = receipt.Date
                }, ct);
            }
            else if (dto.SupplierId.HasValue)
            {
                var supplier = await _uow.Suppliers.GetByIdAsync(dto.SupplierId.Value, ct)
                    ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {dto.SupplierId.Value}");
                receipt.Supplier = supplier;

                var (beforeTotalDebt, afterTotalDebt, _, _) =
                    await DebtHelper.ApplySupplierDebtAsync(_uow, supplier.Id, warehouse, -dto.Amount, ct);

                await _uow.SupplierDebtHistories.AddAsync(new SupplierDebtHistory
                {
                    SupplierId = supplier.Id,
                    Warehouse = warehouse,
                    SourceType = DomainConstants.SourceTypes.Receipt,
                    ReferenceType = DomainConstants.ReferenceTypes.Receipt,
                    ReferenceId = receiptNumber,
                    Reason = $"Thu hoàn tiền từ NCC theo phiếu {receiptNumber}",
                    BeforeDebt = beforeTotalDebt,
                    Delta = -dto.Amount,
                    AfterDebt = afterTotalDebt,
                    CreatedAt = receipt.Date
                }, ct);
            }

            await _uow.Receipts.AddAsync(receipt, ct);
            await _uow.SaveChangesAsync(ct);
            await _uow.CommitAsync(ct);
        }
        catch
        {
            await _uow.RollbackAsync(ct);
            throw;
        }

        await _auditService.SafeLogAsync(
            _currentUser,
            "CREATE",
            "Receipt",
            receipt.ReceiptNumber,
            $"Phiếu thu #{receipt.ReceiptNumber}",
            $"Lập phiếu thu tiền: {dto.Amount:N0}₫ (Hình thức: {(dto.Method == "bank_transfer" ? "Chuyển khoản" : "Tiền mặt")})",
            ct);

        return _mapper.Map<ReceiptDto>(receipt);
    }

    public async Task<bool> DeleteReceiptAsync(long id, CancellationToken ct = default)
    {
        var receipt = await _uow.Receipts.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu thu có ID {id}");

        if (receipt.RelatedVoucherType == "export_voucher" && !string.IsNullOrWhiteSpace(receipt.RelatedVoucherId))
        {
            throw new BusinessRuleException($"Phiếu thu {receipt.ReceiptNumber} được tạo tự động từ Phiếu xuất {receipt.RelatedVoucherId}. Vui lòng hủy hoặc điều chỉnh trực tiếp trên Phiếu xuất tương ứng để đảm bảo toàn vẹn dữ liệu.");
        }

        var receiptNumber = receipt.ReceiptNumber;

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var warehouse = DebtHelper.NormalizeWarehouse(receipt.Warehouse);

            if (receipt.CustomerId.HasValue)
            {
                var (beforeTotalDebt, afterTotalDebt, _, _) =
                    await DebtHelper.ApplyCustomerDebtAsync(_uow, receipt.CustomerId.Value, warehouse, receipt.Amount, ct);

                await _uow.CustomerDebtHistories.AddAsync(new CustomerDebtHistory
                {
                    CustomerId = receipt.CustomerId.Value,
                    Warehouse = warehouse,
                    SourceType = "receipt_deleted",
                    ReferenceType = DomainConstants.ReferenceTypes.Receipt,
                    ReferenceId = receipt.ReceiptNumber,
                    Reason = $"Khôi phục nợ do xóa phiếu thu {receipt.ReceiptNumber}",
                    BeforeDebt = beforeTotalDebt,
                    Delta = receipt.Amount,
                    AfterDebt = afterTotalDebt,
                    CreatedAt = receipt.Date
                }, ct);
            }
            else if (receipt.SupplierId.HasValue)
            {
                var (beforeTotalDebt, afterTotalDebt, _, _) =
                    await DebtHelper.ApplySupplierDebtAsync(_uow, receipt.SupplierId.Value, warehouse, receipt.Amount, ct);

                await _uow.SupplierDebtHistories.AddAsync(new SupplierDebtHistory
                {
                    SupplierId = receipt.SupplierId.Value,
                    Warehouse = warehouse,
                    SourceType = "receipt_deleted",
                    ReferenceType = DomainConstants.ReferenceTypes.Receipt,
                    ReferenceId = receipt.ReceiptNumber,
                    Reason = $"Hoàn tác thu tiền NCC do xóa phiếu thu {receipt.ReceiptNumber}",
                    BeforeDebt = beforeTotalDebt,
                    Delta = receipt.Amount,
                    AfterDebt = afterTotalDebt,
                    CreatedAt = receipt.Date
                }, ct);
            }

            _uow.Receipts.Remove(receipt);
            await _uow.SaveChangesAsync(ct);
            await _uow.CommitAsync(ct);
        }
        catch
        {
            await _uow.RollbackAsync(ct);
            throw;
        }

        await _auditService.SafeLogAsync(
            _currentUser,
            "DELETE",
            "Receipt",
            id.ToString(),
            $"Phiếu thu #{receiptNumber}",
            $"Xóa phiếu thu tiền #{id}",
            ct);

        return true;
    }
}
