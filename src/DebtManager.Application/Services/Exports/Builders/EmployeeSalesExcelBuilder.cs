using System.Globalization;
using System.Text.RegularExpressions;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;
using MiniExcelLibs;

namespace DebtManager.Application.Services.Exports.Builders;

/// <summary>
/// Builds multi-sheet Excel reports for individual or company-wide employee sales.
/// </summary>
public static class EmployeeSalesExcelBuilder
{
    public static async Task<(byte[] Bytes, string FileName)> BuildAsync(
        IUnitOfWork uow,
        int? employeeId,
        string? month,
        string? date,
        string? fromDate,
        string? toDate,
        CancellationToken ct = default)
    {
        Employee? targetEmployee = null;
        if (employeeId.HasValue && employeeId.Value > 0)
        {
            targetEmployee = await uow.Employees.GetByIdAsync(employeeId.Value, ct)
                ?? throw new NotFoundException($"Không tìm thấy nhân viên có ID {employeeId.Value}");
        }

        var periodLabel = ResolvePeriodLabel(month, date, fromDate, toDate);
        var vouchers = await uow.ExportVouchers.GetForEmployeeSalesExcelAsync(targetEmployee?.Id, month, date, fromDate, toDate, ct);

        var sheets = new Dictionary<string, object>();
        string fileName;

        if (targetEmployee != null)
        {
            var safeEmpName = Regex.Replace(targetEmployee.Name.Trim(), @"[^\w\d\-_]", "_");
            fileName = $"BaoCao_DoanhSo_SP_{safeEmpName}_{periodLabel}.xlsx";
            BuildSingleEmployeeSheets(vouchers, sheets);
        }
        else
        {
            fileName = $"BaoCao_DoanhSo_TatCaNhanVien_{periodLabel}.xlsx";
            var allEmployees = await uow.Employees.GetAllOrderedByNameAsync(ct);
            BuildAllEmployeesSheets(vouchers, allEmployees, sheets);
        }

        var tempDir = Path.Combine(Path.GetTempPath(), "debtmanager_exports");
        if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);
        var tempFile = Path.Combine(tempDir, $"emp_sales_{Guid.NewGuid():N}.xlsx");

        await MiniExcel.SaveAsAsync(tempFile, sheets, overwriteFile: true);
        var fileBytes = await File.ReadAllBytesAsync(tempFile, ct);
        try { File.Delete(tempFile); } catch { }

        return (fileBytes, fileName);
    }

    private static string ResolvePeriodLabel(string? month, string? date, string? fromDate, string? toDate)
    {
        if (!string.IsNullOrWhiteSpace(date)) return date.Trim();
        if (!string.IsNullOrWhiteSpace(month)) return month.Trim();
        if (!string.IsNullOrWhiteSpace(fromDate) || !string.IsNullOrWhiteSpace(toDate))
        {
            return $"{fromDate?.Trim() ?? "start"}_den_{toDate?.Trim() ?? "end"}";
        }
        return "ToanBo";
    }

    private static void BuildSingleEmployeeSheets(List<ExportVoucher> vouchers, Dictionary<string, object> sheets)
    {
        var voucherRows = new List<Dictionary<string, object>>();
        int vStt = 1;
        decimal sumSubtotal = 0, sumDiscount = 0, sumTotal = 0, sumPaid = 0, sumUnpaid = 0;

        foreach (var v in vouchers)
        {
            if (v.Status != DomainConstants.VoucherStatuses.Cancelled)
            {
                sumSubtotal += v.SubtotalSale;
                sumDiscount += v.DiscountAmount;
                sumTotal += v.TotalSale;
                sumPaid += v.PaidAmount;
                sumUnpaid += v.UnpaidAmount;
            }

            voucherRows.Add(new Dictionary<string, object>
            {
                ["STT"] = vStt++,
                ["Số phiếu"] = v.VoucherNumber,
                ["Ngày xuất"] = v.Date.ToString("dd/MM/yyyy HH:mm"),
                ["Khách hàng"] = v.Customer?.Name ?? "",
                ["Kho xuất"] = v.Warehouse,
                ["Tiền hàng (VNĐ)"] = v.SubtotalSale,
                ["Chiết khấu (VNĐ)"] = v.DiscountAmount,
                ["Tổng doanh số (VNĐ)"] = v.TotalSale,
                ["Đã thanh toán (VNĐ)"] = v.PaidAmount,
                ["Còn nợ (VNĐ)"] = v.UnpaidAmount,
                ["Trạng thái"] = v.Status == "cancelled" ? "Đã hủy" : "Hoạt động",
                ["Ghi chú"] = v.Notes ?? ""
            });
        }

        voucherRows.Add(new Dictionary<string, object>
        {
            ["STT"] = "TỔNG CỘNG",
            ["Số phiếu"] = $"(Hoạt động: {vouchers.Count(v => v.Status != "cancelled")}/{vouchers.Count} phiếu)",
            ["Ngày xuất"] = "",
            ["Khách hàng"] = "",
            ["Kho xuất"] = "",
            ["Tiền hàng (VNĐ)"] = sumSubtotal,
            ["Chiết khấu (VNĐ)"] = sumDiscount,
            ["Tổng doanh số (VNĐ)"] = sumTotal,
            ["Đã thanh toán (VNĐ)"] = sumPaid,
            ["Còn nợ (VNĐ)"] = sumUnpaid,
            ["Trạng thái"] = "",
            ["Ghi chú"] = ""
        });
        sheets["1.DoanhSo_PhieuXuat"] = voucherRows;

        var activeVouchers = vouchers.Where(v => v.Status != DomainConstants.VoucherStatuses.Cancelled).ToList();
        var productGroups = GroupProducts(activeVouchers.SelectMany(v => v.Items));

        var productRows = new List<Dictionary<string, object>>();
        int pStt = 1;
        decimal totalProductQty = 0, totalProductAmount = 0;

        foreach (var p in productGroups)
        {
            totalProductQty += p.Quantity;
            totalProductAmount += p.TotalAmount;
            decimal percent = sumTotal > 0 ? (p.TotalAmount * 100m / sumTotal) : 0;

            productRows.Add(new Dictionary<string, object>
            {
                ["STT"] = pStt++,
                ["Mã SKU"] = p.Sku,
                ["Tên sản phẩm"] = p.ProductName,
                ["ĐVT"] = p.Uom,
                ["Số lượng bán"] = p.Quantity,
                ["Đơn giá trung bình (VNĐ)"] = p.AvgPrice,
                ["Tổng thành tiền (VNĐ)"] = p.TotalAmount,
                ["Tỷ lệ / Doanh số"] = $"{percent:0.1}%"
            });
        }

        productRows.Add(new Dictionary<string, object>
        {
            ["STT"] = "TỔNG CỘNG",
            ["Mã SKU"] = "",
            ["Tên sản phẩm"] = $"Tổng cộng {productGroups.Count} mặt hàng",
            ["ĐVT"] = "",
            ["Số lượng bán"] = totalProductQty,
            ["Đơn giá trung bình (VNĐ)"] = totalProductQty > 0 ? Math.Round(totalProductAmount / totalProductQty, 0) : 0,
            ["Tổng thành tiền (VNĐ)"] = totalProductAmount,
            ["Tỷ lệ / Doanh số"] = "100%"
        });
        sheets["2.SanPham_BanRa"] = productRows;

        var lineItemRows = new List<Dictionary<string, object>>();
        int lStt = 1;
        foreach (var v in vouchers)
        {
            foreach (var i in v.Items)
            {
                lineItemRows.Add(new Dictionary<string, object>
                {
                    ["STT"] = lStt++,
                    ["Số phiếu"] = v.VoucherNumber,
                    ["Ngày xuất"] = v.Date.ToString("dd/MM/yyyy HH:mm"),
                    ["Khách hàng"] = v.Customer?.Name ?? "",
                    ["Mã SKU"] = i.Product != null ? i.Product.Sku : $"SKU_{i.ProductId}",
                    ["Tên sản phẩm"] = i.Product != null ? i.Product.Name : $"SP_{i.ProductId}",
                    ["ĐVT"] = !string.IsNullOrWhiteSpace(i.UnitName) ? i.UnitName : (i.Product?.Uom ?? ""),
                    ["Số lượng"] = i.Quantity,
                    ["Đơn giá bán (VNĐ)"] = i.SalePrice,
                    ["Thành tiền (VNĐ)"] = i.LineTotal,
                    ["Trạng thái phiếu"] = v.Status == "cancelled" ? "Đã hủy" : "Hoạt động"
                });
            }
        }
        sheets["3.ChiTiet_TungMatHang"] = lineItemRows;
    }

    private static void BuildAllEmployeesSheets(
        List<ExportVoucher> vouchers,
        List<Employee> allEmployees,
        Dictionary<string, object> sheets)
    {
        var activeVouchers = vouchers.Where(v => v.Status != DomainConstants.VoucherStatuses.Cancelled).ToList();
        var summaryRows = new List<Dictionary<string, object>>();
        int eStt = 1;
        decimal gSubtotal = 0, gDiscount = 0, gTotal = 0, gPaid = 0, gUnpaid = 0;
        int gCount = 0;

        foreach (var emp in allEmployees)
        {
            var empVouchers = activeVouchers.Where(v => v.EmployeeId == emp.Id).ToList();
            var subtotal = empVouchers.Sum(v => v.SubtotalSale);
            var discount = empVouchers.Sum(v => v.DiscountAmount);
            var total = empVouchers.Sum(v => v.TotalSale);
            var paid = empVouchers.Sum(v => v.PaidAmount);
            var unpaid = empVouchers.Sum(v => v.UnpaidAmount);

            gSubtotal += subtotal;
            gDiscount += discount;
            gTotal += total;
            gPaid += paid;
            gUnpaid += unpaid;
            gCount += empVouchers.Count;

            summaryRows.Add(new Dictionary<string, object>
            {
                ["STT"] = eStt++,
                ["Tên nhân viên"] = emp.Name,
                ["Số điện thoại"] = emp.Phone ?? "",
                ["Số phiếu xuất"] = empVouchers.Count,
                ["Tiền hàng (VNĐ)"] = subtotal,
                ["Chiết khấu (VNĐ)"] = discount,
                ["Tổng doanh số (VNĐ)"] = total,
                ["Đã thu (VNĐ)"] = paid,
                ["Còn nợ (VNĐ)"] = unpaid,
                ["Ghi chú"] = emp.Notes ?? ""
            });
        }

        var unassignedVouchers = activeVouchers.Where(v => v.EmployeeId == null).ToList();
        foreach (var ug in unassignedVouchers.GroupBy(v => !string.IsNullOrWhiteSpace(v.EmployeeName) ? v.EmployeeName : "Chưa phân công"))
        {
            var uSubtotal = ug.Sum(v => v.SubtotalSale);
            var uDiscount = ug.Sum(v => v.DiscountAmount);
            var uTotal = ug.Sum(v => v.TotalSale);
            var uPaid = ug.Sum(v => v.PaidAmount);
            var uUnpaid = ug.Sum(v => v.UnpaidAmount);

            gCount += ug.Count();
            gSubtotal += uSubtotal;
            gDiscount += uDiscount;
            gTotal += uTotal;
            gPaid += uPaid;
            gUnpaid += uUnpaid;

            summaryRows.Add(new Dictionary<string, object>
            {
                ["STT"] = eStt++,
                ["Tên nhân viên"] = $"{ug.Key} (Đã xóa/Cũ)",
                ["Số điện thoại"] = "",
                ["Số phiếu xuất"] = ug.Count(),
                ["Tiền hàng (VNĐ)"] = uSubtotal,
                ["Chiết khấu (VNĐ)"] = uDiscount,
                ["Tổng doanh số (VNĐ)"] = uTotal,
                ["Đã thu (VNĐ)"] = uPaid,
                ["Còn nợ (VNĐ)"] = uUnpaid,
                ["Ghi chú"] = ""
            });
        }

        summaryRows.Add(new Dictionary<string, object>
        {
            ["STT"] = "TỔNG CỘNG",
            ["Tên nhân viên"] = $"Tổng cộng {summaryRows.Count} nhân sự",
            ["Số điện thoại"] = "",
            ["Số phiếu xuất"] = gCount,
            ["Tiền hàng (VNĐ)"] = gSubtotal,
            ["Chiết khấu (VNĐ)"] = gDiscount,
            ["Tổng doanh số (VNĐ)"] = gTotal,
            ["Đã thu (VNĐ)"] = gPaid,
            ["Còn nợ (VNĐ)"] = gUnpaid,
            ["Ghi chú"] = ""
        });
        sheets["1.TongHop_DoanhSo_NV"] = summaryRows;

        var empItems = activeVouchers
            .SelectMany(v => v.Items.Select(i => new
            {
                EmployeeName = v.Employee?.Name ?? (!string.IsNullOrWhiteSpace(v.EmployeeName) ? v.EmployeeName : "Chưa gán"),
                Item = i
            }))
            .GroupBy(x => new
            {
                x.EmployeeName,
                x.Item.ProductId,
                Sku = x.Item.Product != null ? x.Item.Product.Sku : $"SKU_{x.Item.ProductId}",
                ProductName = x.Item.Product != null ? x.Item.Product.Name : $"SP_{x.Item.ProductId}",
                Uom = !string.IsNullOrWhiteSpace(x.Item.UnitName) ? x.Item.UnitName : (x.Item.Product?.Uom ?? "")
            })
            .Select(g => new
            {
                g.Key.EmployeeName,
                g.Key.Sku,
                g.Key.ProductName,
                g.Key.Uom,
                Quantity = g.Sum(x => x.Item.Quantity),
                TotalAmount = g.Sum(x => x.Item.LineTotal),
                AvgPrice = g.Sum(x => x.Item.Quantity) > 0 ? Math.Round(g.Sum(x => x.Item.LineTotal) / g.Sum(x => x.Item.Quantity), 0) : 0
            })
            .OrderBy(x => x.EmployeeName)
            .ThenByDescending(x => x.TotalAmount)
            .ToList();

        int epStt = 1;
        sheets["2.SanPham_BanRa_TheoNV"] = empItems.Select(ep => new Dictionary<string, object>
        {
            ["STT"] = epStt++,
            ["Nhân viên"] = ep.EmployeeName,
            ["Mã SKU"] = ep.Sku,
            ["Tên sản phẩm"] = ep.ProductName,
            ["ĐVT"] = ep.Uom,
            ["Số lượng bán"] = ep.Quantity,
            ["Đơn giá TB (VNĐ)"] = ep.AvgPrice,
            ["Tổng thành tiền (VNĐ)"] = ep.TotalAmount
        }).ToList();

        var allProductGroups = GroupProducts(activeVouchers.SelectMany(v => v.Items));
        var topProductRows = new List<Dictionary<string, object>>();
        int tpStt = 1;
        decimal tpQty = 0, tpAmount = 0;

        foreach (var tp in allProductGroups)
        {
            tpQty += tp.Quantity;
            tpAmount += tp.TotalAmount;
            topProductRows.Add(new Dictionary<string, object>
            {
                ["STT"] = tpStt++,
                ["Mã SKU"] = tp.Sku,
                ["Tên sản phẩm"] = tp.ProductName,
                ["ĐVT"] = tp.Uom,
                ["Tổng số lượng bán"] = tp.Quantity,
                ["Đơn giá TB (VNĐ)"] = tp.AvgPrice,
                ["Tổng doanh số (VNĐ)"] = tp.TotalAmount
            });
        }

        topProductRows.Add(new Dictionary<string, object>
        {
            ["STT"] = "TỔNG CỘNG",
            ["Mã SKU"] = "",
            ["Tên sản phẩm"] = $"Tổng cộng {allProductGroups.Count} mặt hàng",
            ["ĐVT"] = "",
            ["Tổng số lượng bán"] = tpQty,
            ["Đơn giá TB (VNĐ)"] = tpQty > 0 ? Math.Round(tpAmount / tpQty, 0) : 0,
            ["Tổng doanh số (VNĐ)"] = tpAmount
        });
        sheets["3.SanPham_BanChay_ToanCT"] = topProductRows;

        int avStt = 1;
        sheets["4.ChiTiet_PhieuXuat"] = vouchers.Select(v => new Dictionary<string, object>
        {
            ["STT"] = avStt++,
            ["Số phiếu"] = v.VoucherNumber,
            ["Ngày xuất"] = v.Date.ToString("dd/MM/yyyy HH:mm"),
            ["Nhân viên"] = v.Employee?.Name ?? (!string.IsNullOrWhiteSpace(v.EmployeeName) ? v.EmployeeName : "Chưa gán"),
            ["Khách hàng"] = v.Customer?.Name ?? "",
            ["Kho xuất"] = v.Warehouse,
            ["Tiền hàng (VNĐ)"] = v.SubtotalSale,
            ["Chiết khấu (VNĐ)"] = v.DiscountAmount,
            ["Tổng doanh số (VNĐ)"] = v.TotalSale,
            ["Đã thanh toán (VNĐ)"] = v.PaidAmount,
            ["Còn nợ (VNĐ)"] = v.UnpaidAmount,
            ["Trạng thái"] = v.Status == "cancelled" ? "Đã hủy" : "Hoạt động",
            ["Ghi chú"] = v.Notes ?? ""
        }).ToList();
    }

    private sealed record ProductSummaryRow(string Sku, string ProductName, string Uom, decimal Quantity, decimal TotalAmount, decimal AvgPrice);

    private static List<ProductSummaryRow> GroupProducts(IEnumerable<ExportVoucherItem> items) =>
        items
            .GroupBy(i => new
            {
                i.ProductId,
                ProductName = i.Product != null ? i.Product.Name : $"SP_{i.ProductId}",
                Sku = i.Product != null ? i.Product.Sku : $"SKU_{i.ProductId}",
                Uom = !string.IsNullOrWhiteSpace(i.UnitName) ? i.UnitName : (i.Product?.Uom ?? "")
            })
            .Select(g =>
            {
                var qty = g.Sum(x => x.Quantity);
                var amount = g.Sum(x => x.LineTotal);
                return new ProductSummaryRow(
                    g.Key.Sku,
                    g.Key.ProductName,
                    g.Key.Uom,
                    qty,
                    amount,
                    qty > 0 ? Math.Round(amount / qty, 0) : 0);
            })
            .OrderByDescending(p => p.TotalAmount)
            .ToList();
}
