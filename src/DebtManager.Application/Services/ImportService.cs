using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.ImportVouchers;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class ImportService : IImportService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public ImportService(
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

    public async Task<List<ImportVoucherDto>> GetImportsAsync(
        int? supplierId = null,
        string? month = null,
        string? fromDate = null,
        string? toDate = null,
        string? warehouse = null,
        string? search = null,
        int? customerId = null,
        int? productId = null,
        CancellationToken ct = default)
    {
        var list = await _uow.ImportVouchers.GetListAsync(supplierId, month, fromDate, toDate, warehouse, search, customerId, productId, ct);
        return _mapper.Map<List<ImportVoucherDto>>(list);
    }

    public async Task<ImportPagedResult> GetPagedImportsAsync(
        int? supplierId = null,
        string? month = null,
        string? date = null,
        string? fromDate = null,
        string? toDate = null,
        string? search = null,
        string? warehouse = null,
        int page = 1,
        int pageSize = 15,
        int? customerId = null,
        int? productId = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = pageSize > 0 ? pageSize : 15;

        var paged = await _uow.ImportVouchers.GetPagedAsync(supplierId, month, date, fromDate, toDate, search, warehouse, page, pageSize, customerId, productId, ct);

        return new ImportPagedResult
        {
            Items = _mapper.Map<List<ImportVoucherDto>>(paged.Items),
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize,
            TotalAmount = paged.TotalAmount,
            TotalPaid = paged.TotalPaid,
            TotalDebt = paged.TotalDebt
        };
    }

    public async Task<ImportVoucherDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        var voucher = await _uow.ImportVouchers.GetByIdWithDetailsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu nhập có ID {id}");

        return _mapper.Map<ImportVoucherDto>(voucher);
    }

    public async Task<ImportVoucherDto> CreateImportAsync(CreateImportDto dto, CancellationToken ct = default)
    {
        if (dto.Items == null || dto.Items.Count == 0)
        {
            throw new ValidationException("Phiếu nhập phải có ít nhất 1 sản phẩm");
        }

        var isCustomer = IsCustomerPartner(dto.PartnerType, dto.SupplierId, dto.CustomerId);
        ImportVoucher voucher;

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var (supplier, customer) = await ResolvePartnerAsync(isCustomer, dto.SupplierId, dto.CustomerId, ct);
            var warehouse = NormalizeWarehouse(dto.Warehouse);
            var voucherDate = DebtHelper.NormalizeVoucherDate(dto.Date, DateTime.UtcNow);
            var voucherNumber = $"PN{voucherDate:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

            voucher = new ImportVoucher
            {
                VoucherNumber = voucherNumber,
                Date = voucherDate,
                Warehouse = warehouse,
                PartnerType = isCustomer ? "customer" : "supplier",
                SupplierId = supplier?.Id,
                Supplier = supplier,
                CustomerId = customer?.Id,
                Customer = customer,
                Status = DomainConstants.VoucherStatuses.Confirmed,
                Notes = dto.Notes?.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            var subtotal = await ApplyItemsAndAddStockAsync(
                voucher, dto.Items, warehouse, isCustomer, supplier, customer,
                DomainConstants.SourceTypes.Import, "Nhập hàng", "theo phiếu", voucherDate, voucherDate, ct);

            var (discountAmount, totalAmount, paidAmount, unpaidAmount) =
                CalculateTotals(subtotal, dto.DiscountAmount, dto.PaidAmount);

            voucher.SubtotalAmount = subtotal;
            voucher.DiscountAmount = discountAmount;
            voucher.TotalAmount = totalAmount;
            voucher.PaidAmount = paidAmount;
            voucher.UnpaidAmount = unpaidAmount;

            await ApplyDebtAndPaymentAsync(
                isCustomer, supplier, customer, warehouse, voucherNumber,
                totalAmount, paidAmount, voucherDate,
                DomainConstants.SourceTypes.Import,
                isCustomer
                    ? $"Ghi nhận hàng nhập/trả từ khách theo phiếu {voucherNumber}"
                    : $"Ghi nhận nợ phải trả theo phiếu nhập {voucherNumber}",
                isCustomer
                    ? $"Hoàn tiền nhập hàng/trả hàng theo phiếu {voucherNumber}"
                    : $"Thanh toán tiền nhập hàng theo phiếu {voucherNumber}",
                ct);

            await _uow.ImportVouchers.AddAsync(voucher, ct);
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
            "ImportVoucher",
            voucher.VoucherNumber,
            $"Phiếu nhập #{voucher.VoucherNumber}",
            $"Lập phiếu nhập kho ({(isCustomer ? "Khách hàng" : "NCC")}), Tổng tiền: {voucher.TotalAmount:N0}₫",
            ct);

        return _mapper.Map<ImportVoucherDto>(voucher);
    }

    public async Task<ImportVoucherDto> UpdateImportAsync(long id, UpdateImportDto dto, CancellationToken ct = default)
    {
        if (dto.Items == null || dto.Items.Count == 0)
        {
            throw new ValidationException("Phiếu nhập phải có ít nhất 1 sản phẩm");
        }

        var voucher = await _uow.ImportVouchers.GetByIdWithDetailsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu nhập có ID {id}");

        if (voucher.Status == DomainConstants.VoucherStatuses.Cancelled)
        {
            throw new BusinessRuleException("Không thể chỉnh sửa phiếu nhập đã bị hủy. Hãy khôi phục trước khi sửa.");
        }

        await _uow.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        try
        {
            var oldWarehouse = voucher.Warehouse;
            var wasCustomer = voucher.PartnerType == "customer" || (!voucher.SupplierId.HasValue && voucher.CustomerId.HasValue);

            await AdjustItemsStockAsync(
                voucher.Items, voucher.VoucherNumber, oldWarehouse, restoreStock: false,
                "import_updated_revert", $"Hoàn kho dòng cũ do sửa phiếu nhập {voucher.VoucherNumber}", now, now, ct);

            await RevertOldDebtWithHistoryAsync(wasCustomer, voucher.SupplierId, voucher.CustomerId, oldWarehouse, voucher.VoucherNumber, voucher.TotalAmount, voucher.PaidAmount, voucher.Date, ct);
            await VoucherSettlementHelper.RemoveLinkedPaymentsAsync(_uow, voucher.VoucherNumber, ct);

            _uow.ImportVoucherItems.RemoveRange(voucher.Items);
            voucher.Items.Clear();

            var isNewCustomer = IsCustomerPartner(dto.PartnerType, dto.SupplierId, dto.CustomerId);
            var (newSupplier, newCustomer) = await ResolvePartnerAsync(isNewCustomer, dto.SupplierId, dto.CustomerId, ct);

            var newWarehouse = NormalizeWarehouse(dto.Warehouse);
            var newDate = DebtHelper.NormalizeVoucherDate(dto.Date, voucher.Date);

            voucher.Warehouse = newWarehouse;
            voucher.Date = newDate;
            voucher.PartnerType = isNewCustomer ? "customer" : "supplier";
            voucher.SupplierId = newSupplier?.Id;
            voucher.Supplier = newSupplier;
            voucher.CustomerId = newCustomer?.Id;
            voucher.Customer = newCustomer;
            voucher.Notes = dto.Notes?.Trim();

            var newSubtotal = await ApplyItemsAndAddStockAsync(
                voucher, dto.Items, newWarehouse, isNewCustomer, newSupplier, newCustomer,
                "import_updated", "Cập nhật nhập hàng", "phiếu", newDate, now, ct);

            var (newDiscountAmount, newTotalAmount, newPaidAmount, newUnpaidAmount) =
                CalculateTotals(newSubtotal, dto.DiscountAmount, dto.PaidAmount);

            voucher.SubtotalAmount = newSubtotal;
            voucher.DiscountAmount = newDiscountAmount;
            voucher.TotalAmount = newTotalAmount;
            voucher.PaidAmount = newPaidAmount;
            voucher.UnpaidAmount = newUnpaidAmount;

            await ApplyDebtAndPaymentAsync(
                isNewCustomer, newSupplier, newCustomer, newWarehouse, voucher.VoucherNumber,
                newTotalAmount, newPaidAmount, newDate,
                "import_updated",
                isNewCustomer
                    ? $"Cập nhật công nợ theo phiếu nhập {voucher.VoucherNumber}"
                    : $"Cập nhật nợ phải trả theo phiếu nhập {voucher.VoucherNumber}",
                isNewCustomer
                    ? $"Hoàn tiền nhập hàng theo phiếu {voucher.VoucherNumber} (Đã sửa)"
                    : $"Thanh toán tiền nhập hàng theo phiếu {voucher.VoucherNumber} (Đã sửa)",
                ct);

            _uow.ImportVouchers.Update(voucher);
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
            "UPDATE",
            "ImportVoucher",
            voucher.VoucherNumber,
            $"Phiếu nhập #{voucher.VoucherNumber}",
            $"Chỉnh sửa phiếu nhập kho, Tổng tiền mới: {voucher.TotalAmount:N0}₫",
            ct);

        return _mapper.Map<ImportVoucherDto>(voucher);
    }

    public async Task<bool> UpdateStatusAsync(long id, string action, CancellationToken ct = default)
    {
        var voucher = await _uow.ImportVouchers.GetByIdWithItemsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu nhập có ID {id}");

        if (!action.Equals("cancel", StringComparison.OrdinalIgnoreCase) && !action.Equals("restore", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException($"Hành động '{action}' không được hỗ trợ");
        }

        await _uow.BeginTransactionAsync(ct);
        bool changed;
        try
        {
            changed = await UpdateStatusInternalAsync(voucher, action, ct);
            if (changed)
            {
                _uow.ImportVouchers.Update(voucher);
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
                "ImportVoucher",
                voucher.VoucherNumber,
                $"Phiếu nhập #{voucher.VoucherNumber}",
                $"{(isCancel ? "Hủy" : "Khôi phục")} phiếu nhập #{voucher.VoucherNumber}",
                ct);
        }

        return true;
    }

    public async Task<bool> DeleteImportAsync(long id, CancellationToken ct = default)
    {
        var voucher = await _uow.ImportVouchers.GetByIdWithItemsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu nhập có ID {id}");

        var voucherNumber = voucher.VoucherNumber;

        await _uow.BeginTransactionAsync(ct);
        try
        {
            if (voucher.Status == DomainConstants.VoucherStatuses.Confirmed)
            {
                await UpdateStatusInternalAsync(voucher, "cancel", ct);
            }

            await VoucherSettlementHelper.RemoveLinkedPaymentsAsync(_uow, voucher.VoucherNumber, ct);

            _uow.ImportVoucherItems.RemoveRange(voucher.Items);
            _uow.ImportVouchers.Remove(voucher);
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
            "ImportVoucher",
            id.ToString(),
            $"Phiếu nhập #{voucherNumber}",
            $"Xóa vĩnh viễn phiếu nhập #{id}",
            ct);

        return true;
    }

    private async Task<bool> UpdateStatusInternalAsync(ImportVoucher voucher, string action, CancellationToken ct)
    {
        var isCustomer = voucher.PartnerType == "customer" || (!voucher.SupplierId.HasValue && voucher.CustomerId.HasValue);
        var now = DateTime.UtcNow;

        if (action.Equals("cancel", StringComparison.OrdinalIgnoreCase))
        {
            if (voucher.Status == DomainConstants.VoucherStatuses.Cancelled) return false;

            await AdjustItemsStockAsync(
                voucher.Items, voucher.VoucherNumber, voucher.Warehouse, restoreStock: false,
                "import_cancelled", $"Trừ kho do hủy phiếu nhập {voucher.VoucherNumber}", now, now, ct);

            await CancelPartnerDebtAsync(isCustomer, voucher, voucher.Date, ct);

            voucher.Status = DomainConstants.VoucherStatuses.Cancelled;
            voucher.CancelledAt = DateTime.UtcNow;

            await UpdateLinkedPaymentsStatusAsync(voucher.VoucherNumber, DomainConstants.VoucherStatuses.Cancelled, DateTime.UtcNow, ct);
            return true;
        }

        if (voucher.Status == DomainConstants.VoucherStatuses.Confirmed) return false;

        await AdjustItemsStockAsync(
            voucher.Items, voucher.VoucherNumber, voucher.Warehouse, restoreStock: true,
            "import_restored", $"Cộng lại kho do khôi phục phiếu nhập {voucher.VoucherNumber}", now, now, ct);

        await RestorePartnerDebtAsync(isCustomer, voucher, voucher.Date, ct);

        voucher.Status = DomainConstants.VoucherStatuses.Confirmed;
        voucher.CancelledAt = null;

        await UpdateLinkedPaymentsStatusAsync(voucher.VoucherNumber, DomainConstants.VoucherStatuses.Confirmed, null, ct);
        return true;
    }

    private static bool IsCustomerPartner(string? partnerType, int? supplierId, int? customerId) =>
        partnerType?.ToLower() == "customer" || (!supplierId.HasValue && customerId.HasValue);

    private static string NormalizeWarehouse(string? warehouse) =>
        DebtHelper.NormalizeWarehouse(warehouse);

    private static (decimal DiscountAmount, decimal TotalAmount, decimal PaidAmount, decimal UnpaidAmount) CalculateTotals(
        decimal subtotal,
        decimal requestedDiscount,
        decimal requestedPaid)
    {
        var discountAmount = Math.Clamp(requestedDiscount, 0, subtotal);
        var totalAmount = Math.Max(0, subtotal - discountAmount);
        var paidAmount = Math.Min(totalAmount, Math.Max(0, requestedPaid));
        var unpaidAmount = Math.Max(0, totalAmount - paidAmount);
        return (discountAmount, totalAmount, paidAmount, unpaidAmount);
    }

    private async Task<(Supplier? Supplier, Customer? Customer)> ResolvePartnerAsync(
        bool isCustomer,
        int? supplierId,
        int? customerId,
        CancellationToken ct)
    {
        if (isCustomer)
        {
            var custId = customerId ?? throw new ValidationException("Vui lòng chọn khách hàng");
            var customer = await _uow.Customers.GetByIdAsync(custId, ct)
                ?? throw new NotFoundException($"Không tìm thấy khách hàng với ID {custId}");
            return (null, customer);
        }

        var suppId = supplierId ?? throw new ValidationException("Vui lòng chọn nhà cung cấp");
        var supplier = await _uow.Suppliers.GetByIdAsync(suppId, ct)
            ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {suppId}");
        return (supplier, null);
    }

    private async Task<decimal> ApplyItemsAndAddStockAsync(
        ImportVoucher voucher,
        List<CreateImportItemDto> itemDtos,
        string warehouse,
        bool isCustomer,
        Supplier? supplier,
        Customer? customer,
        string sourceType,
        string actionVerb,
        string voucherWord,
        DateTime changeDate,
        DateTime createdAt,
        CancellationToken ct)
    {
        var productsMap = await StockHelper.LoadProductsMapAsync(_uow, itemDtos.Select(i => i.ProductId), ct);
        var partnerDesc = isCustomer ? $"từ KH {customer!.Name}" : $"từ NCC {supplier!.Name}";

        decimal subtotal = 0;

        foreach (var itemDto in itemDtos)
        {
            if (!productsMap.TryGetValue(itemDto.ProductId, out var product))
            {
                throw new InvalidOperationException($"Không tìm thấy sản phẩm với ID {itemDto.ProductId}");
            }

            var convRate = itemDto.ConversionRate.HasValue && itemDto.ConversionRate.Value > 0 ? itemDto.ConversionRate.Value : 1m;
            var baseQty = itemDto.Quantity * convRate;
            var lineTotal = itemDto.Quantity * itemDto.UnitPrice;
            subtotal += lineTotal;

            voucher.Items.Add(new ImportVoucherItem
            {
                ImportVoucher = voucher,
                ProductId = product.Id,
                Product = product,
                ProductName = product.Name,
                Sku = product.Sku,
                Quantity = itemDto.Quantity,
                UnitName = itemDto.UnitName ?? product.Uom,
                ConversionRate = convRate,
                BaseQuantity = baseQty,
                UnitPrice = itemDto.UnitPrice,
                LineTotal = lineTotal
            });

            var reasonDesc = convRate > 1
                ? $"{actionVerb} {partnerDesc} {voucherWord} {voucher.VoucherNumber} ({itemDto.Quantity} {itemDto.UnitName} = {baseQty} {product.Uom ?? "đv"})"
                : $"{actionVerb} {partnerDesc} {voucherWord} {voucher.VoucherNumber}";

            await StockHelper.ApplyStockDeltaAsync(
                _uow, product, warehouse, baseQty,
                sourceType, DomainConstants.ReferenceTypes.ImportVoucher, voucher.VoucherNumber,
                reasonDesc, changeDate, createdAt, ct);
        }

        return subtotal;
    }

    private async Task AdjustItemsStockAsync(
        IEnumerable<ImportVoucherItem> items,
        string voucherNumber,
        string warehouse,
        bool restoreStock,
        string sourceType,
        string reason,
        DateTime changeDate,
        DateTime createdAt,
        CancellationToken ct)
    {
        var itemList = items.ToList();
        var productsMap = await StockHelper.LoadProductsMapAsync(_uow, itemList.Select(i => i.ProductId), ct);

        foreach (var item in itemList)
        {
            if (!productsMap.TryGetValue(item.ProductId, out var product)) continue;

            var rate = item.ConversionRate > 0 ? item.ConversionRate : 1m;
            var baseQty = item.BaseQuantity > 0 ? item.BaseQuantity : (item.Quantity * rate);
            var delta = restoreStock ? baseQty : -baseQty;

            await StockHelper.ApplyStockDeltaAsync(
                _uow, product, warehouse, delta,
                sourceType, DomainConstants.ReferenceTypes.ImportVoucher, voucherNumber,
                reason, changeDate, createdAt, ct);
        }
    }

    private async Task ApplyDebtAndPaymentAsync(
        bool isCustomer,
        Supplier? supplier,
        Customer? customer,
        string warehouse,
        string voucherNumber,
        decimal totalAmount,
        decimal paidAmount,
        DateTime voucherDate,
        string debtSourceType,
        string debtReason,
        string paymentNotes,
        CancellationToken ct)
    {
        if (totalAmount > 0)
        {
            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, !isCustomer, customer?.Id, supplier?.Id, warehouse, -totalAmount,
                debtSourceType, DomainConstants.ReferenceTypes.ImportVoucher, voucherNumber,
                debtReason, voucherDate, ct);
        }

        var method = isCustomer ? "cash" : "bank_transfer";
        await VoucherSettlementHelper.CreateImportPaymentAsync(
            _uow, isCustomer, customer, supplier, warehouse, voucherNumber,
            paidAmount, voucherDate, method, paymentNotes, ct);
    }

    private async Task RevertOldDebtWithHistoryAsync(
        bool wasCustomer,
        int? oldSupplierId,
        int? oldCustomerId,
        string oldWarehouse,
        string voucherNumber,
        decimal oldTotalAmount,
        decimal oldPaidAmount,
        DateTime voucherDate,
        CancellationToken ct)
    {
        if (oldTotalAmount > 0)
        {
            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, !wasCustomer, oldCustomerId, oldSupplierId, oldWarehouse, oldTotalAmount,
                "import_updated_revert", DomainConstants.ReferenceTypes.ImportVoucher, voucherNumber,
                $"Hoàn nợ cũ do sửa phiếu nhập {voucherNumber}", voucherDate, ct);
        }

        if (oldPaidAmount > 0)
        {
            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, !wasCustomer, oldCustomerId, oldSupplierId, oldWarehouse, -oldPaidAmount,
                "payment_updated_revert", DomainConstants.ReferenceTypes.Payment, voucherNumber,
                $"Hoàn chi cũ do sửa phiếu nhập {voucherNumber}", voucherDate.AddMilliseconds(1), ct);
        }
    }

    private async Task CancelPartnerDebtAsync(bool isCustomer, ImportVoucher voucher, DateTime historyDate, CancellationToken ct)
    {
        if (voucher.TotalAmount > 0)
        {
            var reason = isCustomer
                ? $"Hủy nợ do hủy phiếu nhập {voucher.VoucherNumber}"
                : $"Hủy nợ phải trả do hủy phiếu nhập {voucher.VoucherNumber}";

            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, !isCustomer, voucher.CustomerId, voucher.SupplierId, voucher.Warehouse, voucher.TotalAmount,
                "import_cancelled", DomainConstants.ReferenceTypes.ImportVoucher, voucher.VoucherNumber, reason, historyDate, ct);
        }

        if (voucher.PaidAmount > 0)
        {
            var reason = isCustomer
                ? $"Hủy hoàn tiền do hủy phiếu nhập {voucher.VoucherNumber}"
                : $"Hủy chi tiền trả ngay do hủy phiếu nhập {voucher.VoucherNumber}";

            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, !isCustomer, voucher.CustomerId, voucher.SupplierId, voucher.Warehouse, -voucher.PaidAmount,
                "payment_cancelled", DomainConstants.ReferenceTypes.Payment, voucher.VoucherNumber, reason, historyDate.AddMilliseconds(1), ct);
        }
    }

    private async Task RestorePartnerDebtAsync(bool isCustomer, ImportVoucher voucher, DateTime historyDate, CancellationToken ct)
    {
        if (voucher.TotalAmount > 0)
        {
            var reason = isCustomer
                ? $"Khôi phục nợ theo phiếu nhập {voucher.VoucherNumber}"
                : $"Tăng lại nợ phải trả do khôi phục phiếu nhập {voucher.VoucherNumber}";

            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, !isCustomer, voucher.CustomerId, voucher.SupplierId, voucher.Warehouse, -voucher.TotalAmount,
                "import_restored", DomainConstants.ReferenceTypes.ImportVoucher, voucher.VoucherNumber, reason, historyDate, ct);
        }

        if (voucher.PaidAmount > 0)
        {
            var existingPayments = await _uow.Payments.GetByRelatedVoucherAsync(voucher.VoucherNumber, "import_voucher", ct);
            var existingPayment = existingPayments.FirstOrDefault();

            var reason = isCustomer
                ? $"Khôi phục hoàn tiền theo phiếu nhập {voucher.VoucherNumber}"
                : $"Chi tiền thanh toán do khôi phục phiếu nhập {voucher.VoucherNumber}";

            if (existingPayment == null)
            {
                var method = isCustomer ? "cash" : "bank_transfer";
                await VoucherSettlementHelper.CreateImportPaymentAsync(
                    _uow, isCustomer, voucher.Customer, voucher.Supplier, voucher.Warehouse, voucher.VoucherNumber,
                    voucher.PaidAmount, voucher.Date, method, reason, ct);
            }
            else
            {
                await DebtHelper.RecordPartnerDebtChangeAsync(
                    _uow, !isCustomer, voucher.CustomerId, voucher.SupplierId, voucher.Warehouse, voucher.PaidAmount,
                    DomainConstants.SourceTypes.Payment, DomainConstants.ReferenceTypes.Payment, existingPayment.PaymentNumber,
                    reason, historyDate.AddMilliseconds(1), ct);
            }
        }
    }

    private async Task UpdateLinkedPaymentsStatusAsync(string voucherNumber, string status, DateTime? cancelledAt, CancellationToken ct)
    {
        var linkedPayments = await _uow.Payments.GetByRelatedVoucherAsync(voucherNumber, "import_voucher", ct);

        foreach (var p in linkedPayments)
        {
            p.Status = status;
            p.CancelledAt = cancelledAt;
            _uow.Payments.Update(p);
        }
    }
}
