using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Payments;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class PaymentService : IPaymentService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public PaymentService(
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

    public async Task<List<PaymentDto>> GetPaymentsAsync(
        int? supplierId = null,
        int? customerId = null,
        string? search = null,
        string? month = null,
        string? date = null,
        string? fromDate = null,
        string? toDate = null,
        string? warehouse = null,
        CancellationToken ct = default)
    {
        var list = await _uow.Payments.GetListAsync(supplierId, customerId, search, month, date, fromDate, toDate, warehouse, ct);
        return _mapper.Map<List<PaymentDto>>(list);
    }

    public async Task<PaymentPagedResult> GetPagedPaymentsAsync(
        int? supplierId = null,
        int? customerId = null,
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

        var paged = await _uow.Payments.GetPagedAsync(supplierId, customerId, search, month, date, fromDate, toDate, warehouse, page, pageSize, ct);

        return new PaymentPagedResult
        {
            Items = _mapper.Map<List<PaymentDto>>(paged.Items),
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize,
            TotalAmount = paged.TotalAmount
        };
    }

    public async Task<PaymentDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        var payment = await _uow.Payments.GetByIdWithPartnersAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu chi có ID {id}");

        return _mapper.Map<PaymentDto>(payment);
    }

    public async Task<PaymentDto> CreatePaymentAsync(CreatePaymentDto dto, CancellationToken ct = default)
    {
        if (dto.Amount <= 0)
        {
            throw new ValidationException("Số tiền chi phải lớn hơn 0");
        }
        if (!dto.SupplierId.HasValue && !dto.CustomerId.HasValue)
        {
            throw new ValidationException("Vui lòng chọn đối tác nhận tiền (nhà cung cấp hoặc khách hàng)");
        }
        if (dto.SupplierId.HasValue && dto.CustomerId.HasValue)
        {
            throw new ValidationException("Phiếu chi chỉ được gắn với một đối tác duy nhất");
        }

        Payment payment;
        await _uow.BeginTransactionAsync(ct);
        try
        {
            var paymentNumber = $"PC{(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 100000000):D8}";
            var warehouse = DebtHelper.NormalizeWarehouse(dto.Warehouse);

            payment = new Payment
            {
                PaymentNumber = paymentNumber,
                Date = DebtHelper.NormalizeVoucherDate(dto.Date, DateTime.UtcNow),
                Warehouse = warehouse,
                SupplierId = dto.SupplierId,
                CustomerId = dto.CustomerId,
                Amount = dto.Amount,
                Method = dto.Method,
                Status = DomainConstants.VoucherStatuses.Confirmed,
                RelatedVoucherType = dto.RelatedVoucherType,
                RelatedVoucherId = dto.RelatedVoucherId,
                Notes = dto.Notes?.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            if (dto.SupplierId.HasValue)
            {
                var supplier = await _uow.Suppliers.GetByIdAsync(dto.SupplierId.Value, ct)
                    ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {dto.SupplierId.Value}");
                payment.Supplier = supplier;

                var (beforeTotalDebt, afterTotalDebt, _, _) =
                    await DebtHelper.ApplySupplierDebtAsync(_uow, supplier.Id, warehouse, dto.Amount, ct);

                await _uow.SupplierDebtHistories.AddAsync(new SupplierDebtHistory
                {
                    SupplierId = supplier.Id,
                    Warehouse = warehouse,
                    SourceType = DomainConstants.SourceTypes.Payment,
                    ReferenceType = DomainConstants.ReferenceTypes.Payment,
                    ReferenceId = paymentNumber,
                    Reason = $"Chi tiền trả nợ NCC theo phiếu {paymentNumber}",
                    BeforeDebt = beforeTotalDebt,
                    Delta = dto.Amount,
                    AfterDebt = afterTotalDebt,
                    CreatedAt = payment.Date
                }, ct);
            }
            else if (dto.CustomerId.HasValue)
            {
                var customer = await _uow.Customers.GetByIdAsync(dto.CustomerId.Value, ct)
                    ?? throw new NotFoundException($"Không tìm thấy khách hàng với ID {dto.CustomerId.Value}");
                payment.Customer = customer;

                var (beforeTotalDebt, afterTotalDebt, _, _) =
                    await DebtHelper.ApplyCustomerDebtAsync(_uow, customer.Id, warehouse, dto.Amount, ct);

                await _uow.CustomerDebtHistories.AddAsync(new CustomerDebtHistory
                {
                    CustomerId = customer.Id,
                    Warehouse = warehouse,
                    SourceType = DomainConstants.SourceTypes.Payment,
                    ReferenceType = DomainConstants.ReferenceTypes.Payment,
                    ReferenceId = paymentNumber,
                    Reason = $"Chi trả lại tiền cho khách theo phiếu {paymentNumber}",
                    BeforeDebt = beforeTotalDebt,
                    Delta = dto.Amount,
                    AfterDebt = afterTotalDebt,
                    CreatedAt = payment.Date
                }, ct);
            }

            await _uow.Payments.AddAsync(payment, ct);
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
            "Payment",
            payment.PaymentNumber,
            $"Phiếu chi #{payment.PaymentNumber}",
            $"Lập phiếu chi tiền: {dto.Amount:N0}₫ (Hình thức: {(dto.Method == "bank_transfer" ? "Chuyển khoản" : "Tiền mặt")})",
            ct);

        return _mapper.Map<PaymentDto>(payment);
    }

    public async Task<bool> UpdateStatusAsync(long id, string action, CancellationToken ct = default)
    {
        var payment = await _uow.Payments.GetByIdWithPartnersAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu chi có ID {id}");

        if (!action.Equals("cancel", StringComparison.OrdinalIgnoreCase) && !action.Equals("restore", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException($"Hành động '{action}' không được hỗ trợ");
        }

        if (payment.RelatedVoucherType == "import_voucher" && !string.IsNullOrWhiteSpace(payment.RelatedVoucherId))
        {
            throw new BusinessRuleException($"Phiếu chi {payment.PaymentNumber} được tạo tự động từ Phiếu nhập {payment.RelatedVoucherId}. Vui lòng hủy hoặc điều chỉnh trực tiếp trên Phiếu nhập tương ứng để đảm bảo toàn vẹn dữ liệu.");
        }

        await _uow.BeginTransactionAsync(ct);
        bool changed;
        try
        {
            changed = await UpdateStatusInternalAsync(payment, action, ct);
            if (changed)
            {
                _uow.Payments.Update(payment);
                await _uow.SaveChangesAsync(ct);
            }
            await _uow.CommitAsync(ct);
        }
        catch
        {
            await _uow.RollbackAsync(ct);
            throw;
        }

        if (changed)
        {
            var isCancel = action.Equals("cancel", StringComparison.OrdinalIgnoreCase);
            await _auditService.SafeLogAsync(
                _currentUser,
                isCancel ? "CANCEL" : "STATUS_CHANGE",
                "Payment",
                payment.PaymentNumber,
                $"Phiếu chi #{payment.PaymentNumber}",
                $"{(isCancel ? "Hủy" : "Khôi phục")} phiếu chi #{payment.PaymentNumber}",
                ct);
        }

        return true;
    }

    public async Task<bool> DeletePaymentAsync(long id, CancellationToken ct = default)
    {
        var payment = await _uow.Payments.GetByIdWithPartnersAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu chi có ID {id}");

        if (payment.RelatedVoucherType == "import_voucher" && !string.IsNullOrWhiteSpace(payment.RelatedVoucherId))
        {
            throw new BusinessRuleException($"Phiếu chi {payment.PaymentNumber} được tạo tự động từ Phiếu nhập {payment.RelatedVoucherId}. Vui lòng hủy hoặc điều chỉnh trực tiếp trên Phiếu nhập tương ứng để đảm bảo toàn vẹn dữ liệu.");
        }

        var paymentNumber = payment.PaymentNumber;

        await _uow.BeginTransactionAsync(ct);
        try
        {
            if (payment.Status == DomainConstants.VoucherStatuses.Confirmed)
            {
                await UpdateStatusInternalAsync(payment, "cancel", ct);
            }

            _uow.Payments.Remove(payment);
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
            "Payment",
            id.ToString(),
            $"Phiếu chi #{paymentNumber}",
            $"Xóa vĩnh viễn phiếu chi #{id}",
            ct);

        return true;
    }

    private async Task<bool> UpdateStatusInternalAsync(Payment payment, string action, CancellationToken ct)
    {
        var warehouse = DebtHelper.NormalizeWarehouse(payment.Warehouse);

        if (action.Equals("cancel", StringComparison.OrdinalIgnoreCase))
        {
            if (payment.Status == DomainConstants.VoucherStatuses.Cancelled) return false;

            if (payment.SupplierId.HasValue)
            {
                var (beforeTotalDebt, afterTotalDebt, _, _) =
                    await DebtHelper.ApplySupplierDebtAsync(_uow, payment.SupplierId.Value, warehouse, -payment.Amount, ct);

                await _uow.SupplierDebtHistories.AddAsync(new SupplierDebtHistory
                {
                    SupplierId = payment.SupplierId.Value,
                    Warehouse = warehouse,
                    SourceType = "payment_cancelled",
                    ReferenceType = DomainConstants.ReferenceTypes.Payment,
                    ReferenceId = payment.PaymentNumber,
                    Reason = $"Khôi phục nợ NCC do hủy phiếu chi {payment.PaymentNumber}",
                    BeforeDebt = beforeTotalDebt,
                    Delta = -payment.Amount,
                    AfterDebt = afterTotalDebt,
                    CreatedAt = payment.Date
                }, ct);
            }
            else if (payment.CustomerId.HasValue)
            {
                var (beforeTotalDebt, afterTotalDebt, _, _) =
                    await DebtHelper.ApplyCustomerDebtAsync(_uow, payment.CustomerId.Value, warehouse, -payment.Amount, ct);

                await _uow.CustomerDebtHistories.AddAsync(new CustomerDebtHistory
                {
                    CustomerId = payment.CustomerId.Value,
                    Warehouse = warehouse,
                    SourceType = "payment_cancelled",
                    ReferenceType = DomainConstants.ReferenceTypes.Payment,
                    ReferenceId = payment.PaymentNumber,
                    Reason = $"Hủy phiếu chi cho khách {payment.PaymentNumber}",
                    BeforeDebt = beforeTotalDebt,
                    Delta = -payment.Amount,
                    AfterDebt = afterTotalDebt,
                    CreatedAt = payment.Date
                }, ct);
            }

            payment.Status = DomainConstants.VoucherStatuses.Cancelled;
            payment.CancelledAt = DateTime.UtcNow;
            return true;
        }

        if (payment.Status == DomainConstants.VoucherStatuses.Confirmed) return false;

        if (payment.SupplierId.HasValue)
        {
            var (beforeTotalDebt, afterTotalDebt, _, _) =
                await DebtHelper.ApplySupplierDebtAsync(_uow, payment.SupplierId.Value, warehouse, payment.Amount, ct);

            await _uow.SupplierDebtHistories.AddAsync(new SupplierDebtHistory
            {
                SupplierId = payment.SupplierId.Value,
                Warehouse = warehouse,
                SourceType = "payment_restored",
                ReferenceType = DomainConstants.ReferenceTypes.Payment,
                ReferenceId = payment.PaymentNumber,
                Reason = $"Trừ nợ NCC do khôi phục phiếu chi {payment.PaymentNumber}",
                BeforeDebt = beforeTotalDebt,
                Delta = payment.Amount,
                AfterDebt = afterTotalDebt,
                CreatedAt = payment.Date
            }, ct);
        }
        else if (payment.CustomerId.HasValue)
        {
            var (beforeTotalDebt, afterTotalDebt, _, _) =
                await DebtHelper.ApplyCustomerDebtAsync(_uow, payment.CustomerId.Value, warehouse, payment.Amount, ct);

            await _uow.CustomerDebtHistories.AddAsync(new CustomerDebtHistory
            {
                CustomerId = payment.CustomerId.Value,
                Warehouse = warehouse,
                SourceType = "payment_restored",
                ReferenceType = DomainConstants.ReferenceTypes.Payment,
                ReferenceId = payment.PaymentNumber,
                Reason = $"Khôi phục phiếu chi cho khách {payment.PaymentNumber}",
                BeforeDebt = beforeTotalDebt,
                Delta = payment.Amount,
                AfterDebt = afterTotalDebt,
                CreatedAt = payment.Date
            }, ct);
        }

        payment.Status = DomainConstants.VoucherStatuses.Confirmed;
        payment.CancelledAt = null;
        return true;
    }
}
