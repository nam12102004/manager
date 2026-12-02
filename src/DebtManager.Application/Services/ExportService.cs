using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.ExportVouchers;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class ExportService : IExportService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public ExportService(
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

    public async Task<List<ExportVoucherDto>> GetExportsAsync(
        int? customerId = null,
        string? month = null,
        string? fromDate = null,
        string? toDate = null,
        string? warehouse = null,
        int? employeeId = null,
        string? search = null,
        int? supplierId = null,
        CancellationToken ct = default)
    {
        var list = await _uow.ExportVouchers.GetListAsync(customerId, month, fromDate, toDate, warehouse, employeeId, search, supplierId, ct);
        return _mapper.Map<List<ExportVoucherDto>>(list);
    }

    public async Task<ExportPagedResult> GetPagedExportsAsync(
        int? customerId = null,
        string? month = null,
        string? date = null,
        string? fromDate = null,
        string? toDate = null,
        string? search = null,
        string? warehouse = null,
        int page = 1,
        int pageSize = 15,
        int? employeeId = null,
        int? supplierId = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = pageSize > 0 ? pageSize : 15;

        var paged = await _uow.ExportVouchers.GetPagedAsync(customerId, month, date, fromDate, toDate, search, warehouse, page, pageSize, employeeId, supplierId, ct);

        return new ExportPagedResult
        {
            Items = _mapper.Map<List<ExportVoucherDto>>(paged.Items),
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize,
            TotalSale = paged.TotalSale,
            TotalPaid = paged.TotalPaid,
            TotalDebt = paged.TotalDebt,
            TotalProfit = paged.TotalSale - paged.TotalCost
        };
    }

    public async Task<ExportVoucherDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        var voucher = await _uow.ExportVouchers.GetByIdWithDetailsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu xuất có ID {id}");

        return _mapper.Map<ExportVoucherDto>(voucher);
    }

    public async Task<ExportVoucherDto> CreateExportAsync(CreateExportDto dto, CancellationToken ct = default)
    {
        if (dto.Items == null || dto.Items.Count == 0)
        {
            throw new ValidationException("Phiếu xuất phải có ít nhất 1 sản phẩm");
        }

        var isSupplier = IsSupplierPartner(dto.PartnerType, dto.CustomerId, dto.SupplierId);
        ExportVoucher voucher;

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var (customer, supplier) = await ResolvePartnerAsync(isSupplier, dto.CustomerId, dto.SupplierId, ct);
            var (employee, employeeName) = await ResolveEmployeeAsync(dto.EmployeeId, dto.EmployeeName, ct);

            var warehouse = NormalizeWarehouse(dto.Warehouse);
            var voucherDate = DebtHelper.NormalizeVoucherDate(dto.Date, DateTime.UtcNow);
            var voucherNumber = $"PX{voucherDate:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

            voucher = new ExportVoucher
            {
                VoucherNumber = voucherNumber,
                Date = voucherDate,
                Warehouse = warehouse,
                PartnerType = isSupplier ? "supplier" : "customer",
                CustomerId = customer?.Id,
                Customer = customer,
                SupplierId = supplier?.Id,
                Supplier = supplier,
                EmployeeId = employee?.Id,
                Employee = employee,
                EmployeeName = employeeName,
                Status = DomainConstants.VoucherStatuses.Active,
                Notes = dto.Notes?.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            var (subtotalSale, totalCost) = await ApplyItemsAndDeductStockAsync(
                voucher, dto.Items, warehouse, isSupplier, customer, supplier,
                DomainConstants.SourceTypes.Export, "Xuất hàng", voucherDate, voucherDate, ct);

            var (discountAmount, totalSale, paidAmount, unpaidAmount) =
                CalculateTotals(subtotalSale, dto.DiscountPercent, dto.DiscountValue, dto.PaidAmount);

            voucher.SubtotalSale = subtotalSale;
            voucher.DiscountAmount = discountAmount;
            voucher.TotalCost = totalCost;
            voucher.TotalSale = totalSale;
            voucher.PaidAmount = paidAmount;
            voucher.UnpaidAmount = unpaidAmount;

            await ApplyDebtAndReceiptAsync(
                isSupplier, customer, supplier, warehouse, voucherNumber,
                totalSale, paidAmount, voucherDate,
                DomainConstants.SourceTypes.Export,
                isSupplier ? $"Xuất trả hàng cho NCC theo phiếu {voucherNumber}" : $"Xuất bán hàng theo phiếu {voucherNumber}",
                isSupplier ? $"Thu tiền hoàn trả từ NCC theo phiếu xuất {voucherNumber}" : $"Thu tiền bán hàng ngay theo phiếu xuất {voucherNumber}",
                ct);

            await _uow.ExportVouchers.AddAsync(voucher, ct);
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
            "ExportVoucher",
            voucher.VoucherNumber,
            $"Phiếu xuất #{voucher.VoucherNumber}",
            $"Lập phiếu xuất kho ({(isSupplier ? "NCC" : "Khách hàng")}){(!string.IsNullOrWhiteSpace(voucher.EmployeeName) ? $" (NV: {voucher.EmployeeName})" : string.Empty)}, Tổng tiền: {voucher.TotalSale:N0}₫",
            ct);

        return _mapper.Map<ExportVoucherDto>(voucher);
    }

    public async Task<ExportVoucherDto> UpdateExportAsync(long id, UpdateExportDto dto, CancellationToken ct = default)
    {
        if (dto.Items == null || dto.Items.Count == 0)
        {
            throw new ValidationException("Phiếu xuất phải có ít nhất 1 sản phẩm");
        }

        var voucher = await _uow.ExportVouchers.GetByIdWithDetailsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu xuất có ID {id}");

        if (voucher.Status == DomainConstants.VoucherStatuses.Cancelled)
        {
            throw new BusinessRuleException("Không thể chỉnh sửa phiếu xuất đã bị hủy. Hãy khôi phục trước khi sửa.");
        }

        await _uow.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        try
        {
            var oldWarehouse = voucher.Warehouse;
            var wasSupplier = voucher.PartnerType == "supplier" || (!voucher.CustomerId.HasValue && voucher.SupplierId.HasValue);

            await AdjustItemsStockAsync(
                voucher.Items, voucher.VoucherNumber, oldWarehouse, restoreStock: true,
                "export_updated_revert", $"Hoàn kho dòng cũ do sửa phiếu xuất {voucher.VoucherNumber}", now, now, ct);

            await RevertOldDebtWithHistoryAsync(wasSupplier, voucher.CustomerId, voucher.SupplierId, oldWarehouse, voucher.VoucherNumber, voucher.TotalSale, voucher.PaidAmount, voucher.Date, ct);
            await VoucherSettlementHelper.RemoveLinkedReceiptsAsync(_uow, voucher.VoucherNumber, ct);

            _uow.ExportVoucherItems.RemoveRange(voucher.Items);
            voucher.Items.Clear();

            var isNewSupplier = IsSupplierPartner(dto.PartnerType, dto.CustomerId, dto.SupplierId);
            var (newCustomer, newSupplier) = await ResolvePartnerAsync(isNewSupplier, dto.CustomerId, dto.SupplierId, ct);
            var (employee, employeeName) = await ResolveEmployeeAsync(dto.EmployeeId, dto.EmployeeName, ct);

            var newWarehouse = NormalizeWarehouse(dto.Warehouse);
            var newDate = DebtHelper.NormalizeVoucherDate(dto.Date, voucher.Date);

            voucher.Warehouse = newWarehouse;
            voucher.Date = newDate;
            voucher.PartnerType = isNewSupplier ? "supplier" : "customer";
            voucher.CustomerId = newCustomer?.Id;
            voucher.Customer = newCustomer;
            voucher.SupplierId = newSupplier?.Id;
            voucher.Supplier = newSupplier;
            voucher.EmployeeId = employee?.Id;
            voucher.Employee = employee;
            voucher.EmployeeName = employeeName;
            voucher.Notes = dto.Notes?.Trim();

            var (newSubtotalSale, newTotalCost) = await ApplyItemsAndDeductStockAsync(
                voucher, dto.Items, newWarehouse, isNewSupplier, newCustomer, newSupplier,
                "export_updated", "Cập nhật xuất hàng", newDate, now, ct);

            var (newDiscountAmount, newTotalSale, newPaidAmount, newUnpaidAmount) =
                CalculateTotals(newSubtotalSale, dto.DiscountPercent, dto.DiscountValue, dto.PaidAmount);

            voucher.SubtotalSale = newSubtotalSale;
            voucher.DiscountAmount = newDiscountAmount;
            voucher.TotalCost = newTotalCost;
            voucher.TotalSale = newTotalSale;
            voucher.PaidAmount = newPaidAmount;
            voucher.UnpaidAmount = newUnpaidAmount;

            await ApplyDebtAndReceiptAsync(
                isNewSupplier, newCustomer, newSupplier, newWarehouse, voucher.VoucherNumber,
                newTotalSale, newPaidAmount, newDate,
                "export_updated",
                $"Cập nhật công nợ theo phiếu xuất {voucher.VoucherNumber}",
                isNewSupplier
                    ? $"Thu tiền hoàn trả từ NCC theo phiếu xuất {voucher.VoucherNumber} (Đã sửa)"
                    : $"Thu tiền bán hàng ngay theo phiếu xuất {voucher.VoucherNumber} (Đã sửa)",
                ct);

            _uow.ExportVouchers.Update(voucher);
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
            "ExportVoucher",
            voucher.VoucherNumber,
            $"Phiếu xuất #{voucher.VoucherNumber}",
            $"Chỉnh sửa phiếu xuất kho, Tổng tiền mới: {voucher.TotalSale:N0}₫",
            ct);

        return _mapper.Map<ExportVoucherDto>(voucher);
    }

    public async Task<bool> UpdateStatusAsync(long id, string action, CancellationToken ct = default)
    {
        var voucher = await _uow.ExportVouchers.GetByIdWithItemsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu xuất có ID {id}");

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
                _uow.ExportVouchers.Update(voucher);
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
                "ExportVoucher",
                voucher.VoucherNumber,
                $"Phiếu xuất #{voucher.VoucherNumber}",
                $"{(isCancel ? "Hủy" : "Khôi phục")} phiếu xuất #{voucher.VoucherNumber}",
                ct);
        }

        return true;
    }

    public async Task<bool> DeleteExportAsync(long id, CancellationToken ct = default)
    {
        var voucher = await _uow.ExportVouchers.GetByIdWithItemsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy phiếu xuất có ID {id}");

        var voucherNumber = voucher.VoucherNumber;

        await _uow.BeginTransactionAsync(ct);
        try
        {
            if (voucher.Status == DomainConstants.VoucherStatuses.Active)
            {
                await UpdateStatusInternalAsync(voucher, "cancel", ct);
            }

            await VoucherSettlementHelper.RemoveLinkedReceiptsAsync(_uow, voucher.VoucherNumber, ct);

            _uow.ExportVoucherItems.RemoveRange(voucher.Items);
            _uow.ExportVouchers.Remove(voucher);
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
            "ExportVoucher",
            id.ToString(),
            $"Phiếu xuất #{voucherNumber}",
            $"Xóa vĩnh viễn phiếu xuất #{id}",
            ct);

        return true;
    }

    private async Task<bool> UpdateStatusInternalAsync(ExportVoucher voucher, string action, CancellationToken ct)
    {
        var isSupplier = voucher.PartnerType == "supplier" || (!voucher.CustomerId.HasValue && voucher.SupplierId.HasValue);
        var now = DateTime.UtcNow;

        if (action.Equals("cancel", StringComparison.OrdinalIgnoreCase))
        {
            if (voucher.Status == DomainConstants.VoucherStatuses.Cancelled) return false;

            await AdjustItemsStockAsync(
                voucher.Items, voucher.VoucherNumber, voucher.Warehouse, restoreStock: true,
                "export_cancelled", $"Hoàn kho do hủy phiếu {voucher.VoucherNumber}", now, now, ct);

            await CancelPartnerDebtAsync(isSupplier, voucher, voucher.Date, ct);

            voucher.Status = DomainConstants.VoucherStatuses.Cancelled;
            voucher.CancelledAt = DateTime.UtcNow;

            await VoucherSettlementHelper.RemoveLinkedReceiptsAsync(_uow, voucher.VoucherNumber, ct);
            return true;
        }

        if (voucher.Status == DomainConstants.VoucherStatuses.Active) return false;

        await AdjustItemsStockAsync(
            voucher.Items, voucher.VoucherNumber, voucher.Warehouse, restoreStock: false,
            "export_restored", $"Trừ kho do khôi phục phiếu {voucher.VoucherNumber}", now, now, ct);

        await RestorePartnerDebtAsync(isSupplier, voucher, voucher.Date, ct);

        voucher.Status = DomainConstants.VoucherStatuses.Active;
        voucher.CancelledAt = null;
        return true;
    }

    private static bool IsSupplierPartner(string? partnerType, int? customerId, int? supplierId) =>
        partnerType?.ToLower() == "supplier" || (!customerId.HasValue && supplierId.HasValue);

    private static string NormalizeWarehouse(string? warehouse) =>
        DebtHelper.NormalizeWarehouse(warehouse);

    private static (decimal DiscountAmount, decimal TotalSale, decimal PaidAmount, decimal UnpaidAmount) CalculateTotals(
        decimal subtotalSale,
        decimal? discountPercent,
        decimal? discountValue,
        decimal requestedPaidAmount)
    {
        decimal discountAmount = 0;
        if (discountPercent.HasValue && discountPercent.Value > 0)
        {
            discountAmount = subtotalSale * (discountPercent.Value / 100m);
        }
        else if (discountValue.HasValue && discountValue.Value > 0)
        {
            discountAmount = discountValue.Value;
        }
        discountAmount = Math.Clamp(discountAmount, 0, subtotalSale);

        var totalSale = subtotalSale - discountAmount;
        var paidAmount = Math.Min(totalSale, Math.Max(0, requestedPaidAmount));
        var unpaidAmount = Math.Max(0, totalSale - paidAmount);
        return (discountAmount, totalSale, paidAmount, unpaidAmount);
    }

    private async Task<(Customer? Customer, Supplier? Supplier)> ResolvePartnerAsync(
        bool isSupplier,
        int? customerId,
        int? supplierId,
        CancellationToken ct)
    {
        if (isSupplier)
        {
            var suppId = supplierId ?? throw new ValidationException("Vui lòng chọn nhà cung cấp");
            var supplier = await _uow.Suppliers.GetByIdAsync(suppId, ct)
                ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {suppId}");
            return (null, supplier);
        }

        var custId = customerId ?? throw new ValidationException("Vui lòng chọn khách hàng");
        var customer = await _uow.Customers.GetByIdAsync(custId, ct)
            ?? throw new NotFoundException($"Không tìm thấy khách hàng với ID {custId}");
        return (customer, null);
    }

    private async Task<(Employee? Employee, string? EmployeeName)> ResolveEmployeeAsync(
        int? employeeId,
        string? rawEmployeeName,
        CancellationToken ct)
    {
        var employeeName = string.IsNullOrWhiteSpace(rawEmployeeName) ? null : rawEmployeeName.Trim();
        if (!employeeId.HasValue || employeeId.Value <= 0)
        {
            return (null, employeeName);
        }

        var employee = await _uow.Employees.GetByIdAsync(employeeId.Value, ct);
        if (employee != null)
        {
            employeeName = employee.Name;
        }
        return (employee, employeeName);
    }

    private async Task<(decimal SubtotalSale, decimal TotalCost)> ApplyItemsAndDeductStockAsync(
        ExportVoucher voucher,
        List<CreateExportItemDto> itemDtos,
        string warehouse,
        bool isSupplier,
        Customer? customer,
        Supplier? supplier,
        string sourceType,
        string actionVerb,
        DateTime changeDate,
        DateTime createdAt,
        CancellationToken ct)
    {
        var productsMap = await StockHelper.LoadProductsMapAsync(_uow, itemDtos.Select(i => i.ProductId), ct);
        var partnerDesc = isSupplier ? $"cho NCC {supplier!.Name}" : $"cho KH {customer!.Name}";

        decimal subtotalSale = 0;
        decimal totalCost = 0;

        foreach (var itemDto in itemDtos)
        {
            if (!productsMap.TryGetValue(itemDto.ProductId, out var product))
            {
                throw new InvalidOperationException($"Không tìm thấy sản phẩm với ID {itemDto.ProductId}");
            }

            var convRate = itemDto.ConversionRate.HasValue && itemDto.ConversionRate.Value > 0 ? itemDto.ConversionRate.Value : 1m;
            var baseQty = itemDto.Quantity * convRate;
            var salePrice = itemDto.SalePrice ?? (convRate > 1 ? product.RetailPrice * convRate : product.RetailPrice);
            var unitCost = product.UnitCost;
            var lineTotal = itemDto.Quantity * salePrice;

            subtotalSale += lineTotal;
            totalCost += baseQty * unitCost;

            voucher.Items.Add(new ExportVoucherItem
            {
                ExportVoucher = voucher,
                ProductId = product.Id,
                Product = product,
                Quantity = itemDto.Quantity,
                UnitName = itemDto.UnitName ?? product.Uom,
                ConversionRate = convRate,
                BaseQuantity = baseQty,
                UnitCost = unitCost,
                SalePrice = salePrice,
                LineTotal = lineTotal
            });

            var reasonDesc = convRate > 1
                ? $"{actionVerb} {partnerDesc} phiếu {voucher.VoucherNumber} ({itemDto.Quantity} {itemDto.UnitName} = {baseQty} {product.Uom ?? "đv"})"
                : $"{actionVerb} {partnerDesc} phiếu {voucher.VoucherNumber}";

            await StockHelper.ApplyStockDeltaAsync(
                _uow, product, warehouse, -baseQty,
                sourceType, DomainConstants.ReferenceTypes.ExportVoucher, voucher.VoucherNumber,
                reasonDesc, changeDate, createdAt, ct);
        }

        return (subtotalSale, totalCost);
    }

    private async Task AdjustItemsStockAsync(
        IEnumerable<ExportVoucherItem> items,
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
                sourceType, DomainConstants.ReferenceTypes.ExportVoucher, voucherNumber,
                reason, changeDate, createdAt, ct);
        }
    }

    private async Task ApplyDebtAndReceiptAsync(
        bool isSupplier,
        Customer? customer,
        Supplier? supplier,
        string warehouse,
        string voucherNumber,
        decimal totalSale,
        decimal paidAmount,
        DateTime voucherDate,
        string debtSourceType,
        string debtReason,
        string receiptNotes,
        CancellationToken ct)
    {
        if (totalSale > 0)
        {
            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, isSupplier, customer?.Id, supplier?.Id, warehouse, totalSale,
                debtSourceType, DomainConstants.ReferenceTypes.ExportVoucher, voucherNumber,
                debtReason, voucherDate, ct);
        }

        await VoucherSettlementHelper.CreateExportReceiptAsync(
            _uow, isSupplier, customer, supplier, warehouse, voucherNumber,
            paidAmount, voucherDate, receiptNotes, ct);
    }

    private async Task RevertOldDebtWithHistoryAsync(
        bool wasSupplier,
        int? oldCustomerId,
        int? oldSupplierId,
        string oldWarehouse,
        string voucherNumber,
        decimal oldTotalSale,
        decimal oldPaidAmount,
        DateTime voucherDate,
        CancellationToken ct)
    {
        if (oldTotalSale > 0)
        {
            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, wasSupplier, oldCustomerId, oldSupplierId, oldWarehouse, -oldTotalSale,
                "export_updated_revert", DomainConstants.ReferenceTypes.ExportVoucher, voucherNumber,
                $"Hoàn nợ cũ do sửa phiếu xuất {voucherNumber}", voucherDate, ct);
        }

        if (oldPaidAmount > 0)
        {
            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, wasSupplier, oldCustomerId, oldSupplierId, oldWarehouse, oldPaidAmount,
                "receipt_updated_revert", DomainConstants.ReferenceTypes.Receipt, voucherNumber,
                $"Hoàn thu cũ do sửa phiếu xuất {voucherNumber}", voucherDate.AddMilliseconds(1), ct);
        }
    }

    private async Task CancelPartnerDebtAsync(bool isSupplier, ExportVoucher voucher, DateTime historyDate, CancellationToken ct)
    {
        if (voucher.TotalSale > 0)
        {
            var reason = isSupplier
                ? $"Hủy giảm nợ do hủy phiếu xuất {voucher.VoucherNumber}"
                : $"Hủy ghi nợ do hủy phiếu xuất {voucher.VoucherNumber}";

            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, isSupplier, voucher.CustomerId, voucher.SupplierId, voucher.Warehouse, -voucher.TotalSale,
                "export_cancelled", DomainConstants.ReferenceTypes.ExportVoucher, voucher.VoucherNumber, reason, historyDate, ct);
        }

        if (voucher.PaidAmount > 0)
        {
            var reason = isSupplier
                ? $"Hủy thu tiền hoàn trả do hủy phiếu xuất {voucher.VoucherNumber}"
                : $"Hủy thu tiền bán ngay do hủy phiếu xuất {voucher.VoucherNumber}";

            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, isSupplier, voucher.CustomerId, voucher.SupplierId, voucher.Warehouse, voucher.PaidAmount,
                "receipt_cancelled", DomainConstants.ReferenceTypes.Receipt, voucher.VoucherNumber, reason, historyDate.AddMilliseconds(1), ct);
        }
    }

    private async Task RestorePartnerDebtAsync(bool isSupplier, ExportVoucher voucher, DateTime historyDate, CancellationToken ct)
    {
        if (voucher.TotalSale > 0)
        {
            var reason = isSupplier
                ? $"Khôi phục giảm nợ NCC do khôi phục phiếu xuất {voucher.VoucherNumber}"
                : $"Tăng lại nợ do khôi phục phiếu xuất {voucher.VoucherNumber}";

            await DebtHelper.RecordPartnerDebtChangeAsync(
                _uow, isSupplier, voucher.CustomerId, voucher.SupplierId, voucher.Warehouse, voucher.TotalSale,
                "export_restored", DomainConstants.ReferenceTypes.ExportVoucher, voucher.VoucherNumber, reason, historyDate, ct);
        }

        if (voucher.PaidAmount > 0)
        {
            var receiptDate = voucher.Date;
            var existingReceipts = await _uow.Receipts.GetByRelatedVoucherAsync(voucher.VoucherNumber, "export_voucher", ct);
            var existingReceipt = existingReceipts.FirstOrDefault();

            var reason = isSupplier
                ? $"Thu tiền hoàn trả từ NCC theo phiếu xuất {voucher.VoucherNumber} (Khôi phục)"
                : $"Thu tiền bán hàng ngay theo phiếu xuất {voucher.VoucherNumber} (Khôi phục)";

            if (existingReceipt == null)
            {
                await VoucherSettlementHelper.CreateExportReceiptAsync(
                    _uow, isSupplier, voucher.Customer, voucher.Supplier, voucher.Warehouse, voucher.VoucherNumber,
                    voucher.PaidAmount, receiptDate, reason, ct, historyDate.AddMilliseconds(1));
            }
            else
            {
                await DebtHelper.RecordPartnerDebtChangeAsync(
                    _uow, isSupplier, voucher.CustomerId, voucher.SupplierId, voucher.Warehouse, -voucher.PaidAmount,
                    DomainConstants.SourceTypes.Receipt, DomainConstants.ReferenceTypes.Receipt, existingReceipt.ReceiptNumber,
                    reason, historyDate.AddMilliseconds(1), ct);
            }
        }
    }
}
