using System.Globalization;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Common;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;

namespace DebtManager.Application.Services.Ledgers;

/// <summary>
/// Centralized read-model service for building Customer, Supplier, and Product transaction ledgers.
/// </summary>
public static class EntityLedgerService
{
    public static async Task<EntityLedgerResponseDto> GetCustomerLedgerAsync(
        IUnitOfWork uow,
        int customerId,
        string? warehouse = null,
        string? month = null,
        string? fromDate = null,
        string? toDate = null,
        CancellationToken ct = default)
    {
        var customer = await uow.Customers.GetByIdAsync(customerId, ct)
            ?? throw new NotFoundException($"Không tìm thấy khách hàng với ID {customerId}");

        var (wh, isAllWh) = NormalizeWarehouse(warehouse);
        var whFilter = isAllWh ? null : wh;
        var (startDate, endDate) = ResolveDateRange(month, fromDate, toDate);
        var ledgerItems = new List<EntityLedgerItemDto>();

        var exports = await uow.ExportVouchers.GetActiveByCustomerAsync(customerId, whFilter, startDate, endDate, ct);
        foreach (var exp in exports)
        {
            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = exp.Id,
                Date = exp.Date,
                VoucherNumber = exp.VoucherNumber,
                VoucherType = "export",
                VoucherTypeLabel = "Xuất bán",
                Warehouse = exp.Warehouse,
                Description = string.IsNullOrWhiteSpace(exp.Notes) ? $"Xuất bán nợ theo phiếu {exp.VoucherNumber}" : exp.Notes,
                ImportAmount = 0,
                ExportAmount = exp.TotalSale,
                ReceiptAmount = exp.PaidAmount,
                PaymentAmount = 0
            });
        }

        var imports = await uow.ImportVouchers.GetActiveByCustomerAsync(customerId, whFilter, startDate, endDate, ct);
        foreach (var im in imports)
        {
            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = im.Id,
                Date = im.Date,
                VoucherNumber = im.VoucherNumber,
                VoucherType = "import",
                VoucherTypeLabel = "Khách trả hàng",
                Warehouse = im.Warehouse,
                Description = string.IsNullOrWhiteSpace(im.Notes) ? $"Nhập hàng/trả từ khách theo phiếu {im.VoucherNumber}" : im.Notes,
                ImportAmount = im.TotalAmount,
                ExportAmount = 0,
                ReceiptAmount = 0,
                PaymentAmount = im.PaidAmount
            });
        }

        var receipts = await uow.Receipts.GetByPartnerAsync(customerId, null, whFilter, startDate, endDate, ct);
        foreach (var rc in receipts)
        {
            if (rc.RelatedVoucherType == "export_voucher" && exports.Any(e => e.VoucherNumber == rc.RelatedVoucherId))
            {
                continue;
            }

            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = rc.Id,
                Date = rc.Date,
                VoucherNumber = rc.ReceiptNumber,
                VoucherType = "receipt",
                VoucherTypeLabel = "Thu tiền",
                Warehouse = rc.Warehouse,
                Description = string.IsNullOrWhiteSpace(rc.Notes) ? $"Thu tiền công nợ theo phiếu {rc.ReceiptNumber}" : rc.Notes,
                ImportAmount = 0,
                ExportAmount = 0,
                ReceiptAmount = rc.Amount,
                PaymentAmount = 0
            });
        }

        var payments = await uow.Payments.GetActiveByPartnerAsync(customerId, null, whFilter, startDate, endDate, ct);
        foreach (var pm in payments)
        {
            if (pm.RelatedVoucherType == "import_voucher" && imports.Any(i => i.VoucherNumber == pm.RelatedVoucherId))
            {
                continue;
            }

            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = pm.Id,
                Date = pm.Date,
                VoucherNumber = pm.PaymentNumber,
                VoucherType = "payment",
                VoucherTypeLabel = "Chi tiền",
                Warehouse = pm.Warehouse,
                Description = string.IsNullOrWhiteSpace(pm.Notes) ? $"Chi tiền trả lại cho khách theo phiếu {pm.PaymentNumber}" : pm.Notes,
                ImportAmount = 0,
                ExportAmount = 0,
                ReceiptAmount = 0,
                PaymentAmount = pm.Amount
            });
        }

        var histories = await uow.CustomerDebtHistories.GetManualAdjustmentsAsync(customerId, whFilter, startDate, endDate, ct);
        foreach (var h in histories)
        {
            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = h.Id,
                Date = h.CreatedAt,
                VoucherNumber = h.ReferenceId ?? $"DC{h.Id:D5}",
                VoucherType = "adjust",
                VoucherTypeLabel = "Điều chỉnh",
                Warehouse = h.Warehouse,
                Description = string.IsNullOrWhiteSpace(h.Note) ? (h.Reason ?? "Điều chỉnh công nợ") : $"{h.Reason} - {h.Note}",
                ImportAmount = 0,
                ExportAmount = h.Delta > 0 ? h.Delta : 0,
                ReceiptAmount = h.Delta < 0 ? -h.Delta : 0,
                PaymentAmount = 0
            });
        }

        decimal netChangeAfterEnd = 0;
        if (endDate.HasValue)
        {
            var expAfter = await uow.ExportVouchers.SumActiveAfterDateAsync(customerId, whFilter, endDate.Value, ct);
            var impAfter = await uow.ImportVouchers.SumActiveAfterDateByCustomerAsync(customerId, whFilter, endDate.Value, ct);
            var rcAfter = await uow.Receipts.SumAfterDateAsync(customerId, null, whFilter, endDate.Value, ct);
            var pmAfter = await uow.Payments.SumActiveAfterDateAsync(customerId, null, whFilter, endDate.Value, ct);
            var adjAfter = await uow.CustomerDebtHistories.SumManualAdjustmentsAfterAsync(customerId, whFilter, endDate.Value, ct);

            netChangeAfterEnd = expAfter + pmAfter - impAfter - rcAfter + adjAfter;
        }

        decimal currentBalance;
        if (!isAllWh)
        {
            var whDebtRecord = await uow.CustomerWarehouseDebts.GetByCustomerAndWarehouseAsync(customerId, wh, ct);
            currentBalance = whDebtRecord?.Debt ?? 0;
        }
        else
        {
            currentBalance = customer.Debt;
        }

        var closingBalance = currentBalance - netChangeAfterEnd;
        var periodNetChange = ledgerItems.Sum(i => (i.ExportAmount + i.PaymentAmount) - (i.ReceiptAmount + i.ImportAmount));
        var openingBalance = closingBalance - periodNetChange;

        var sorted = ledgerItems.OrderBy(i => i.Date).ThenBy(i => i.Id).ToList();
        if (openingBalance != 0)
        {
            var earliestDate = sorted.Count > 0 ? sorted[0].Date.AddSeconds(-1) : (startDate ?? DateTime.UtcNow);
            sorted.Insert(0, new EntityLedgerItemDto
            {
                Id = 0,
                Date = earliestDate,
                VoucherNumber = "DUDAY",
                VoucherType = "init",
                VoucherTypeLabel = "Số dư đầu",
                Warehouse = isAllWh ? null : wh,
                Description = startDate.HasValue ? "Số dư nợ đầu kỳ" : "Số dư công nợ ban đầu",
                ImportAmount = 0,
                ExportAmount = openingBalance > 0 ? openingBalance : 0,
                ReceiptAmount = openingBalance < 0 ? -openingBalance : 0,
                PaymentAmount = 0,
                Balance = openingBalance
            });
        }

        decimal runningBalance = openingBalance;
        for (int i = openingBalance != 0 ? 1 : 0; i < sorted.Count; i++)
        {
            var item = sorted[i];
            runningBalance += (item.ExportAmount + item.PaymentAmount) - (item.ReceiptAmount + item.ImportAmount);
            item.Balance = runningBalance;
        }

        var resultList = sorted.OrderByDescending(i => i.Date).ThenByDescending(i => i.Id).ToList();
        return BuildResponse(customer.Id, customer.Code, customer.Name, isAllWh, wh, currentBalance, resultList);
    }

    public static async Task<EntityLedgerResponseDto> GetSupplierLedgerAsync(
        IUnitOfWork uow,
        int supplierId,
        string? warehouse = null,
        string? month = null,
        string? fromDate = null,
        string? toDate = null,
        CancellationToken ct = default)
    {
        var supplier = await uow.Suppliers.GetByIdAsync(supplierId, ct)
            ?? throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {supplierId}");

        var (wh, isAllWh) = NormalizeWarehouse(warehouse);
        var whFilter = isAllWh ? null : wh;
        var (startDate, endDate) = ResolveDateRange(month, fromDate, toDate);
        var ledgerItems = new List<EntityLedgerItemDto>();

        var imports = await uow.ImportVouchers.GetActiveBySupplierAsync(supplierId, whFilter, startDate, endDate, ct);
        foreach (var im in imports)
        {
            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = im.Id,
                Date = im.Date,
                VoucherNumber = im.VoucherNumber,
                VoucherType = "import",
                VoucherTypeLabel = "Phiếu nhập",
                Warehouse = im.Warehouse,
                Description = string.IsNullOrWhiteSpace(im.Notes) ? $"Nhập hàng hóa {im.VoucherNumber}" : im.Notes,
                ImportAmount = im.TotalAmount,
                ExportAmount = 0,
                ReceiptAmount = 0,
                PaymentAmount = im.PaidAmount
            });
        }

        var exports = await uow.ExportVouchers.GetActiveBySupplierAsync(supplierId, whFilter, startDate, endDate, ct);
        foreach (var exp in exports)
        {
            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = exp.Id,
                Date = exp.Date,
                VoucherNumber = exp.VoucherNumber,
                VoucherType = "export",
                VoucherTypeLabel = "Xuất trả NCC",
                Warehouse = exp.Warehouse,
                Description = string.IsNullOrWhiteSpace(exp.Notes) ? $"Xuất trả hàng NCC theo phiếu {exp.VoucherNumber}" : exp.Notes,
                ImportAmount = 0,
                ExportAmount = exp.TotalSale,
                ReceiptAmount = exp.PaidAmount,
                PaymentAmount = 0
            });
        }

        var payments = await uow.Payments.GetActiveByPartnerAsync(null, supplierId, whFilter, startDate, endDate, ct);
        foreach (var pm in payments)
        {
            if (pm.RelatedVoucherType == "import_voucher" && imports.Any(i => i.VoucherNumber == pm.RelatedVoucherId))
            {
                continue;
            }

            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = pm.Id,
                Date = pm.Date,
                VoucherNumber = pm.PaymentNumber,
                VoucherType = "payment",
                VoucherTypeLabel = "Phiếu chi",
                Warehouse = pm.Warehouse,
                Description = string.IsNullOrWhiteSpace(pm.Notes) ? $"Chi tiền thanh toán công nợ theo phiếu {pm.PaymentNumber}" : pm.Notes,
                ImportAmount = 0,
                ExportAmount = 0,
                ReceiptAmount = 0,
                PaymentAmount = pm.Amount
            });
        }

        var receipts = await uow.Receipts.GetByPartnerAsync(null, supplierId, whFilter, startDate, endDate, ct);
        foreach (var rc in receipts)
        {
            if (rc.RelatedVoucherType == "export_voucher" && exports.Any(e => e.VoucherNumber == rc.RelatedVoucherId))
            {
                continue;
            }

            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = rc.Id,
                Date = rc.Date,
                VoucherNumber = rc.ReceiptNumber,
                VoucherType = "receipt",
                VoucherTypeLabel = "Phiếu thu",
                Warehouse = rc.Warehouse,
                Description = string.IsNullOrWhiteSpace(rc.Notes) ? $"Thu tiền NCC hoàn trả ({rc.Method})" : rc.Notes,
                ImportAmount = 0,
                ExportAmount = 0,
                ReceiptAmount = rc.Amount,
                PaymentAmount = 0
            });
        }

        var histories = await uow.SupplierDebtHistories.GetManualAdjustmentsAsync(supplierId, whFilter, startDate, endDate, ct);
        foreach (var h in histories)
        {
            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = h.Id,
                Date = h.CreatedAt,
                VoucherNumber = h.ReferenceId ?? $"DC{h.Id:D5}",
                VoucherType = "adjust",
                VoucherTypeLabel = "Điều chỉnh",
                Warehouse = h.Warehouse,
                Description = string.IsNullOrWhiteSpace(h.Note) ? (h.Reason ?? "Điều chỉnh công nợ") : $"{h.Reason} - {h.Note}",
                ImportAmount = h.Delta < 0 ? -h.Delta : 0,
                ExportAmount = 0,
                ReceiptAmount = 0,
                PaymentAmount = h.Delta > 0 ? h.Delta : 0
            });
        }

        decimal netChangeAfterEnd = 0;
        if (endDate.HasValue)
        {
            var impAfter = await uow.ImportVouchers.SumActiveAfterDateAsync(supplierId, whFilter, endDate.Value, ct);
            var expAfter = await uow.ExportVouchers.SumActiveAfterDateBySupplierAsync(supplierId, whFilter, endDate.Value, ct);
            var rcAfter = await uow.Receipts.SumAfterDateAsync(null, supplierId, whFilter, endDate.Value, ct);
            var pmAfter = await uow.Payments.SumActiveAfterDateAsync(null, supplierId, whFilter, endDate.Value, ct);
            var adjAfter = await uow.SupplierDebtHistories.SumManualAdjustmentsAfterAsync(supplierId, whFilter, endDate.Value, ct);
            netChangeAfterEnd = -impAfter + expAfter + pmAfter - rcAfter + adjAfter;
        }

        decimal currentBalance;
        if (!isAllWh)
        {
            var whDebtRecord = await uow.SupplierWarehouseDebts.GetBySupplierAndWarehouseAsync(supplierId, wh, ct);
            currentBalance = whDebtRecord?.Debt ?? 0;
        }
        else
        {
            currentBalance = supplier.Debt;
        }

        var closingBalance = currentBalance - netChangeAfterEnd;
        var periodNetChange = ledgerItems.Sum(i => (i.PaymentAmount + i.ExportAmount) - (i.ImportAmount + i.ReceiptAmount));
        var openingBalance = closingBalance - periodNetChange;

        var sorted = ledgerItems.OrderBy(i => i.Date).ThenBy(i => i.Id).ToList();
        if (openingBalance != 0)
        {
            var earliestDate = sorted.Count > 0 ? sorted[0].Date.AddSeconds(-1) : (startDate ?? DateTime.UtcNow);
            sorted.Insert(0, new EntityLedgerItemDto
            {
                Id = 0,
                Date = earliestDate,
                VoucherNumber = "DUDAY",
                VoucherType = "init",
                VoucherTypeLabel = "Số dư đầu",
                Warehouse = isAllWh ? null : wh,
                Description = startDate.HasValue ? "Số dư nợ đầu kỳ" : "Số dư công nợ ban đầu",
                ImportAmount = openingBalance < 0 ? -openingBalance : 0,
                ExportAmount = 0,
                ReceiptAmount = 0,
                PaymentAmount = openingBalance > 0 ? openingBalance : 0,
                Balance = openingBalance
            });
        }

        decimal runningBalance = openingBalance;
        for (int i = openingBalance != 0 ? 1 : 0; i < sorted.Count; i++)
        {
            var item = sorted[i];
            runningBalance += (item.PaymentAmount + item.ExportAmount) - (item.ImportAmount + item.ReceiptAmount);
            item.Balance = runningBalance;
        }

        var resultList = sorted.OrderByDescending(i => i.Date).ThenByDescending(i => i.Id).ToList();
        return BuildResponse(supplier.Id, supplier.Code, supplier.Name, isAllWh, wh, currentBalance, resultList);
    }

    public static async Task<EntityLedgerResponseDto> GetProductLedgerAsync(
        IUnitOfWork uow,
        int productId,
        string? warehouse = null,
        string? month = null,
        string? fromDate = null,
        string? toDate = null,
        CancellationToken ct = default)
    {
        var product = await uow.Products.GetByIdAsync(productId, ct)
            ?? throw new NotFoundException($"Không tìm thấy sản phẩm với ID {productId}");

        var (wh, isAllWh) = NormalizeWarehouse(warehouse);
        var whFilter = isAllWh ? null : wh;
        var (startDate, endDate) = ResolveDateRange(month, fromDate, toDate);
        var ledgerItems = new List<EntityLedgerItemDto>();

        var importItems = await uow.ImportVoucherItems.GetActiveByProductWithPartnersAsync(productId, whFilter, startDate, endDate, ct);
        foreach (var im in importItems)
        {
            var uName = !string.IsNullOrWhiteSpace(im.UnitName) ? im.UnitName : (product.Uom ?? "cái");
            var partnerName = (im.ImportVoucher.PartnerType == "customer" ? im.ImportVoucher.Customer?.Name : im.ImportVoucher.Supplier?.Name)
                ?? im.ImportVoucher.Supplier?.Name ?? im.ImportVoucher.Customer?.Name ?? "Đối tác";
            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = im.Id,
                Date = im.ImportVoucher.Date,
                VoucherNumber = im.ImportVoucher.VoucherNumber,
                VoucherType = "import",
                VoucherTypeLabel = "Phiếu nhập",
                Warehouse = im.ImportVoucher.Warehouse,
                Description = $"Nhập {im.Quantity} {uName} x {im.UnitPrice:N0}₫ từ {partnerName}",
                ImportQty = im.BaseQuantity > 0 ? im.BaseQuantity : im.Quantity,
                ImportAmount = im.LineTotal,
                ExportQty = 0,
                ExportAmount = 0,
                ReceiptAmount = 0,
                PaymentAmount = 0
            });
        }

        var exportItems = await uow.ExportVoucherItems.GetActiveByProductWithPartnersAsync(productId, whFilter, startDate, endDate, ct);
        foreach (var ex in exportItems)
        {
            var uName = !string.IsNullOrWhiteSpace(ex.UnitName) ? ex.UnitName : (product.Uom ?? "cái");
            var partnerName = (ex.ExportVoucher.PartnerType == "supplier" ? ex.ExportVoucher.Supplier?.Name : ex.ExportVoucher.Customer?.Name)
                ?? ex.ExportVoucher.Customer?.Name ?? ex.ExportVoucher.Supplier?.Name ?? "Khách lẻ";
            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = ex.Id,
                Date = ex.ExportVoucher.Date,
                VoucherNumber = ex.ExportVoucher.VoucherNumber,
                VoucherType = "export",
                VoucherTypeLabel = "Phiếu xuất",
                Warehouse = ex.ExportVoucher.Warehouse,
                Description = $"Xuất {ex.Quantity} {uName} x {ex.SalePrice:N0}₫ cho {partnerName}",
                ImportQty = 0,
                ImportAmount = 0,
                ExportQty = ex.BaseQuantity > 0 ? ex.BaseQuantity : ex.Quantity,
                ExportAmount = ex.LineTotal,
                ReceiptAmount = 0,
                PaymentAmount = 0
            });
        }

        var histories = await uow.StockHistories.GetManualAdjustmentsAsync(productId, whFilter, startDate, endDate, ct);
        foreach (var h in histories)
        {
            var absQty = Math.Abs(h.Delta);
            var val = absQty * product.UnitCost;
            ledgerItems.Add(new EntityLedgerItemDto
            {
                Id = h.Id,
                Date = h.ChangeDate,
                VoucherNumber = h.ReferenceId ?? $"KK{h.Id:D5}",
                VoucherType = "adjust",
                VoucherTypeLabel = "Kiểm kê",
                Warehouse = h.Warehouse,
                Description = string.IsNullOrWhiteSpace(h.Note) ? (h.Reason ?? "Kiểm kê kho") : $"{h.Reason} - {h.Note}",
                ImportQty = h.Delta > 0 ? h.Delta : 0,
                ImportAmount = h.Delta > 0 ? val : 0,
                ExportQty = h.Delta < 0 ? -h.Delta : 0,
                ExportAmount = h.Delta < 0 ? val : 0,
                ReceiptAmount = 0,
                PaymentAmount = 0
            });
        }

        decimal currentBalance = isAllWh
            ? product.TotalStock
            : (wh == "warehouse1" ? product.StockWarehouse1
               : wh == "warehouse2" ? product.StockWarehouse2
               : wh == "warehouse3" ? product.StockWarehouse3
               : product.GetAllWarehouseStocks().GetValueOrDefault(wh, 0));

        decimal netChangeAfterEnd = 0;
        if (endDate.HasValue)
        {
            var impAfter = await uow.ImportVoucherItems.SumActiveQuantityAfterDateAsync(productId, whFilter, endDate.Value, ct);
            var expAfter = await uow.ExportVoucherItems.SumActiveQuantityAfterDateAsync(productId, whFilter, endDate.Value, ct);
            var adjAfter = await uow.StockHistories.SumManualAdjustmentsAfterAsync(productId, whFilter, endDate.Value, ct);

            netChangeAfterEnd = impAfter - expAfter + adjAfter;
        }

        var closingStock = currentBalance - netChangeAfterEnd;
        var periodNetChange = ledgerItems.Sum(i => i.ImportQty - i.ExportQty);
        var openingStock = closingStock - periodNetChange;

        var sorted = ledgerItems.OrderBy(i => i.Date).ThenBy(i => i.Id).ToList();
        if (openingStock != 0)
        {
            var earliestDate = sorted.Count > 0 ? sorted[0].Date.AddSeconds(-1) : (startDate ?? DateTime.UtcNow);
            sorted.Insert(0, new EntityLedgerItemDto
            {
                Id = 0,
                Date = earliestDate,
                VoucherNumber = "DUDAY",
                VoucherType = "init",
                VoucherTypeLabel = "Tồn đầu",
                Warehouse = isAllWh ? "Tất cả kho" : wh,
                Description = startDate.HasValue ? "Số lượng tồn đầu kỳ" : "Số lượng tồn ban đầu",
                ImportQty = openingStock > 0 ? openingStock : 0,
                ImportAmount = (openingStock > 0 ? openingStock : 0) * product.UnitCost,
                ExportQty = openingStock < 0 ? -openingStock : 0,
                ExportAmount = (openingStock < 0 ? -openingStock : 0) * product.UnitCost,
                ReceiptAmount = 0,
                PaymentAmount = 0,
                Balance = openingStock
            });
        }

        decimal runningStock = openingStock;
        for (int i = openingStock != 0 ? 1 : 0; i < sorted.Count; i++)
        {
            var item = sorted[i];
            runningStock += (item.ImportQty - item.ExportQty);
            item.Balance = runningStock;
        }

        var resultList = sorted.OrderByDescending(i => i.Date).ThenByDescending(i => i.Id).ToList();
        var response = BuildResponse(product.Id, product.Sku, product.Name, isAllWh, wh, currentBalance, resultList);
        response.TotalImportQty = resultList.Sum(i => i.ImportQty);
        response.TotalExportQty = resultList.Sum(i => i.ExportQty);
        return response;
    }

    private static (string Warehouse, bool IsAllWarehouses) NormalizeWarehouse(string? warehouse)
    {
        var wh = (warehouse ?? "").Trim().ToLower();
        var isAllWh = string.IsNullOrEmpty(wh) || wh == "all" || wh == "overview";
        return (wh, isAllWh);
    }

    private static (DateTime? StartDate, DateTime? EndDate) ResolveDateRange(string? month, string? fromDate, string? toDate)
    {
        DateTime? startDate = null;
        DateTime? endDate = null;

        if (!string.IsNullOrWhiteSpace(fromDate) && DateTime.TryParse(fromDate.Trim(), out var pFrom))
        {
            startDate = new DateTime(pFrom.Year, pFrom.Month, pFrom.Day, 0, 0, 0, DateTimeKind.Utc);
        }
        if (!string.IsNullOrWhiteSpace(toDate) && DateTime.TryParse(toDate.Trim(), out var pTo))
        {
            endDate = new DateTime(pTo.Year, pTo.Month, pTo.Day, 0, 0, 0, DateTimeKind.Utc).AddDays(1);
        }

        if (string.IsNullOrWhiteSpace(fromDate) && string.IsNullOrWhiteSpace(toDate) && !string.IsNullOrWhiteSpace(month))
        {
            if (DateTime.TryParseExact(month.Trim(), "yyyy-MM-dd", null, DateTimeStyles.None, out var parsedDate))
            {
                startDate = new DateTime(parsedDate.Year, parsedDate.Month, parsedDate.Day, 0, 0, 0, DateTimeKind.Utc);
                endDate = startDate.Value.AddDays(1);
            }
            else if (DateTime.TryParseExact(month.Trim(), "yyyy-MM", null, DateTimeStyles.None, out var parsedMonth))
            {
                startDate = new DateTime(parsedMonth.Year, parsedMonth.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                endDate = startDate.Value.AddMonths(1);
            }
        }

        return (startDate, endDate);
    }

    private static EntityLedgerResponseDto BuildResponse(
        int entityId,
        string entityCode,
        string entityName,
        bool isAllWh,
        string wh,
        decimal currentBalance,
        List<EntityLedgerItemDto> resultList) => new()
    {
        EntityId = entityId,
        EntityCode = entityCode,
        EntityName = entityName,
        Warehouse = isAllWh ? "Tất cả kho" : wh,
        TotalImport = resultList.Where(i => i.VoucherType != "init").Sum(i => i.ImportAmount),
        TotalExport = resultList.Where(i => i.VoucherType != "init").Sum(i => i.ExportAmount),
        TotalReceipt = resultList.Where(i => i.VoucherType != "init").Sum(i => i.ReceiptAmount),
        TotalPayment = resultList.Where(i => i.VoucherType != "init").Sum(i => i.PaymentAmount),
        CurrentBalance = currentBalance,
        Items = resultList
    };
}
