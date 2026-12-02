using System.Globalization;
using DebtManager.Application.DTOs.Exports;
using DebtManager.Application.Interfaces.Repositories;
using static DebtManager.Application.Services.Exports.ReportMetadataHelper;

namespace DebtManager.Application.Services.Exports.Builders;

internal static class SalesPurchaseReportBuilder
{
    internal static async Task BuildSalesReportAsync(
        Dictionary<string, object> sheets,
        ExportReportRequestDto request,
        List<TimeBucket> buckets,
        DateTime start,
        DateTime end,
        IUnitOfWork uow,
        CancellationToken ct)
    {
        var records = await uow.ExportVoucherItems.GetSalesReportRecordsAsync(
            start, end, request.CustomerIds, request.Warehouses, request.ProductIds, request.EmployeeIds, ct);

        var rows = MatrixPivotBuilder.GenerateStandardMatrixRows(
            records.Select(r => new MatrixPivotBuilder.StandardRecord
            {
                Date = r.Date,
                ProductId = r.ProductId,
                ProductSku = r.ProductSku,
                ProductName = r.ProductName,
                Unit = r.Unit,
                PartnerId = r.CustomerId ?? 0,
                PartnerCode = r.CustomerCode,
                PartnerName = string.IsNullOrEmpty(r.CustomerName) ? "Khách lẻ" : r.CustomerName,
                EmployeeId = r.EmployeeId,
                EmployeeName = string.IsNullOrEmpty(r.EmployeeName) ? "Chưa phân công" : r.EmployeeName,
                Warehouse = r.Warehouse,
                Quantity = r.Quantity,
                Amount = r.Amount,
                Price = r.Price
            }).ToList(),
            buckets,
            request.GroupBy,
            request.IncludeQuantity,
            request.IncludeAmount || request.IncludeRevenue,
            request.IncludeAvgPrice || request.IncludePrice,
            valueHeader: "Doanh số",
            partnerHeader: "Khách hàng",
            breakdownByWarehouse: request.BreakdownByWarehouse,
            requestedWarehouses: request.Warehouses);

        sheets["Xuat_Ban"] = rows;

        if (request.IncludeDetailSheet)
        {
            sheets["Chi_Tiet"] = records.Select(r => new Dictionary<string, object>
            {
                ["Ngày chứng từ"] = r.Date.ToString("dd/MM/yyyy"),
                ["Số phiếu"] = r.VoucherNumber,
                ["Nhân viên"] = string.IsNullOrEmpty(r.EmployeeName) ? "Chưa phân công" : r.EmployeeName,
                ["Mã KH"] = r.CustomerCode,
                ["Khách hàng"] = string.IsNullOrEmpty(r.CustomerName) ? "Khách lẻ" : r.CustomerName,
                ["Kho"] = r.Warehouse,
                ["Mã SKU"] = r.ProductSku,
                ["Sản phẩm"] = r.ProductName,
                ["ĐVT"] = r.Unit,
                ["Số lượng"] = r.Quantity,
                ["Đơn giá"] = r.Price,
                ["Thành tiền"] = r.Amount
            }).ToList();
        }
    }

    // ==========================================
    // 2. PURCHASES REPORT (Nhập Hàng)
    // ==========================================
    internal static async Task BuildPurchasesReportAsync(
        Dictionary<string, object> sheets,
        ExportReportRequestDto request,
        List<TimeBucket> buckets,
        DateTime start,
        DateTime end,
        IUnitOfWork uow,
        CancellationToken ct)
    {
        var records = await uow.ImportVoucherItems.GetPurchaseReportRecordsAsync(
            start, end, request.SupplierIds, request.Warehouses, request.ProductIds, ct);

        var rows = MatrixPivotBuilder.GenerateStandardMatrixRows(
            records.Select(r => new MatrixPivotBuilder.StandardRecord
            {
                Date = r.Date,
                ProductId = r.ProductId,
                ProductSku = r.ProductSku,
                ProductName = r.ProductName,
                Unit = r.Unit,
                PartnerId = r.SupplierId ?? 0,
                PartnerCode = r.SupplierCode,
                PartnerName = string.IsNullOrEmpty(r.SupplierName) ? "Nhà cung cấp" : r.SupplierName,
                Warehouse = r.Warehouse,
                Quantity = r.Quantity,
                Amount = r.Amount,
                Price = r.Price
            }).ToList(),
            buckets,
            request.GroupBy,
            request.IncludeQuantity,
            request.IncludeAmount || request.IncludeRevenue,
            request.IncludeAvgPrice || request.IncludePrice,
            valueHeader: "Tiền nhập",
            partnerHeader: "Nhà cung cấp",
            breakdownByWarehouse: request.BreakdownByWarehouse,
            requestedWarehouses: request.Warehouses);

        sheets["Nhap_Hang"] = rows;

        if (request.IncludeDetailSheet)
        {
            sheets["Chi_Tiet"] = records.Select(r => new Dictionary<string, object>
            {
                ["Ngày chứng từ"] = r.Date.ToString("dd/MM/yyyy"),
                ["Số phiếu"] = r.VoucherNumber,
                ["Mã NCC"] = r.SupplierCode,
                ["Nhà cung cấp"] = string.IsNullOrEmpty(r.SupplierName) ? "Nhà cung cấp" : r.SupplierName,
                ["Kho"] = r.Warehouse,
                ["Mã SKU"] = r.ProductSku,
                ["Sản phẩm"] = r.ProductName,
                ["ĐVT"] = r.Unit,
                ["Số lượng"] = r.Quantity,
                ["Giá nhập"] = r.Price,
                ["Thành tiền"] = r.Amount
            }).ToList();
        }
    }

    // ==========================================
    // 3. IN-OUT REPORT (Nhập - Xuất Sản Phẩm)
    // ==========================================
}
