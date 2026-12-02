using System.Globalization;
using DebtManager.Application.DTOs.Exports;
using DebtManager.Application.Interfaces.Repositories;
using static DebtManager.Application.Services.Exports.ReportMetadataHelper;

namespace DebtManager.Application.Services.Exports.Builders;

internal static class InventoryInOutReportBuilder
{
    internal static async Task BuildInOutReportAsync(
        Dictionary<string, object> sheets,
        ExportReportRequestDto request,
        List<TimeBucket> buckets,
        DateTime start,
        DateTime end,
        IUnitOfWork uow,
        CancellationToken ct)
    {
        var impRecords = await uow.ImportVoucherItems.GetPurchaseReportRecordsAsync(
            start, end, null, request.Warehouses, request.ProductIds, ct);

        var imports = impRecords.Select(i => new
        {
            i.Date,
            i.VoucherNumber,
            i.Warehouse,
            i.SupplierName,
            i.ProductId,
            i.ProductSku,
            i.ProductName,
            i.Unit,
            i.Quantity,
            UnitPrice = i.Price,
            i.Amount
        }).ToList();

        var expRecords = await uow.ExportVoucherItems.GetSalesReportRecordsAsync(
            start, end, null, request.Warehouses, request.ProductIds, null, ct);

        var exports = expRecords.Select(e => new
        {
            e.Date,
            e.VoucherNumber,
            e.Warehouse,
            e.CustomerName,
            e.ProductId,
            e.ProductSku,
            e.ProductName,
            e.Unit,
            e.Quantity,
            UnitPrice = e.Price,
            e.Amount
        }).ToList();

        // Group rows by Product or Warehouse_Product
        var isWarehouseGroup = request.GroupBy.Equals("warehouse_product", StringComparison.OrdinalIgnoreCase);

        var allProductKeys = imports.Select(i => (i.ProductId, i.ProductSku, i.ProductName, i.Unit, isWarehouseGroup ? i.Warehouse : ""))
            .Concat(exports.Select(e => (e.ProductId, e.ProductSku, e.ProductName, e.Unit, isWarehouseGroup ? e.Warehouse : "")))
            .Distinct()
            .OrderBy(p => p.Item5)
            .ThenBy(p => p.ProductSku)
            .ToList();

        var rows = new List<Dictionary<string, object>>();

        // Totals per bucket
        var totalInQtyByBucket = new decimal[buckets.Count];
        var totalInAmtByBucket = new decimal[buckets.Count];
        var totalOutQtyByBucket = new decimal[buckets.Count];
        var totalOutAmtByBucket = new decimal[buckets.Count];

        decimal grandTotalInQty = 0;
        decimal grandTotalInAmt = 0;
        decimal grandTotalOutQty = 0;
        decimal grandTotalOutAmt = 0;

        int stt = 1;
        foreach (var p in allProductKeys)
        {
            var row = new Dictionary<string, object>
            {
                ["STT"] = stt++,
                ["Mã SKU"] = p.ProductSku,
                ["Tên sản phẩm"] = p.ProductName,
                ["ĐVT"] = p.Unit
            };
            if (isWarehouseGroup) row["Kho"] = p.Item5;

            decimal rowInQty = 0;
            decimal rowInAmt = 0;
            decimal rowOutQty = 0;
            decimal rowOutAmt = 0;

            for (int b = 0; b < buckets.Count; b++)
            {
                var bucket = buckets[b];
                var inMatches = imports.Where(i => i.ProductId == p.ProductId
                    && (!isWarehouseGroup || i.Warehouse == p.Item5)
                    && i.Date >= bucket.Start && i.Date < bucket.EndExclusive);

                var outMatches = exports.Where(e => e.ProductId == p.ProductId
                    && (!isWarehouseGroup || e.Warehouse == p.Item5)
                    && e.Date >= bucket.Start && e.Date < bucket.EndExclusive);

                decimal inQ = inMatches.Sum(i => i.Quantity);
                decimal inA = inMatches.Sum(i => i.Amount);
                decimal outQ = outMatches.Sum(e => e.Quantity);
                decimal outA = outMatches.Sum(e => e.Amount);

                rowInQty += inQ;
                rowInAmt += inA;
                rowOutQty += outQ;
                rowOutAmt += outA;

                totalInQtyByBucket[b] += inQ;
                totalInAmtByBucket[b] += inA;
                totalOutQtyByBucket[b] += outQ;
                totalOutAmtByBucket[b] += outA;

                row[$"{bucket.Header} Nhập (SL)"] = inQ;
                if (request.IncludeAmount) row[$"{bucket.Header} Tiền nhập"] = inA;
                row[$"{bucket.Header} Xuất (SL)"] = outQ;
                if (request.IncludeAmount) row[$"{bucket.Header} Doanh số"] = outA;
                row[$"{bucket.Header} Chênh lệch SL"] = inQ - outQ;
            }

            row["Tổng Nhập (SL)"] = rowInQty;
            if (request.IncludeAmount) row["Tổng Tiền Nhập"] = rowInAmt;
            row["Tổng Xuất (SL)"] = rowOutQty;
            if (request.IncludeAmount) row["Tổng Doanh Số"] = rowOutAmt;
            row["Chênh Lệch SL"] = rowInQty - rowOutQty;

            grandTotalInQty += rowInQty;
            grandTotalInAmt += rowInAmt;
            grandTotalOutQty += rowOutQty;
            grandTotalOutAmt += rowOutAmt;

            rows.Add(row);
        }

        // Summary Total Row
        var totalRow = new Dictionary<string, object>
        {
            ["STT"] = "TỔNG",
            ["Mã SKU"] = "CỘNG",
            ["Tên sản phẩm"] = $"Toàn bộ ({allProductKeys.Count} mặt hàng)",
            ["ĐVT"] = ""
        };
        if (isWarehouseGroup) totalRow["Kho"] = "";

        for (int b = 0; b < buckets.Count; b++)
        {
            var bucket = buckets[b];
            totalRow[$"{bucket.Header} Nhập (SL)"] = totalInQtyByBucket[b];
            if (request.IncludeAmount) totalRow[$"{bucket.Header} Tiền nhập"] = totalInAmtByBucket[b];
            totalRow[$"{bucket.Header} Xuất (SL)"] = totalOutQtyByBucket[b];
            if (request.IncludeAmount) totalRow[$"{bucket.Header} Doanh số"] = totalOutAmtByBucket[b];
            totalRow[$"{bucket.Header} Chênh lệch SL"] = totalInQtyByBucket[b] - totalOutQtyByBucket[b];
        }

        totalRow["Tổng Nhập (SL)"] = grandTotalInQty;
        if (request.IncludeAmount) totalRow["Tổng Tiền Nhập"] = grandTotalInAmt;
        totalRow["Tổng Xuất (SL)"] = grandTotalOutQty;
        if (request.IncludeAmount) totalRow["Tổng Doanh Số"] = grandTotalOutAmt;
        totalRow["Chênh Lệch SL"] = grandTotalInQty - grandTotalOutQty;

        rows.Add(totalRow);
        sheets["Nhap_Xuat_SP"] = rows;

        if (request.IncludeDetailSheet)
        {
            var detailRows = new List<Dictionary<string, object>>();
            int dStt = 1;

            var inRecords = imports.Select(i => new
            {
                i.Date,
                ActionType = "Nhập kho",
                i.VoucherNumber,
                i.Warehouse,
                i.ProductSku,
                i.ProductName,
                i.Unit,
                PartnerType = "Nhà cung cấp",
                Partner = i.SupplierName,
                InQty = i.Quantity,
                InPrice = i.UnitPrice,
                InAmt = i.Amount,
                OutQty = 0m,
                OutPrice = 0m,
                OutAmt = 0m
            });

            var outRecords = exports.Select(e => new
            {
                e.Date,
                ActionType = "Xuất kho",
                e.VoucherNumber,
                e.Warehouse,
                e.ProductSku,
                e.ProductName,
                e.Unit,
                PartnerType = "Khách hàng",
                Partner = e.CustomerName,
                InQty = 0m,
                InPrice = 0m,
                InAmt = 0m,
                OutQty = e.Quantity,
                OutPrice = e.UnitPrice,
                OutAmt = e.Amount
            });

            var combined = inRecords.Concat(outRecords)
                .OrderBy(r => r.Date)
                .ThenBy(r => r.VoucherNumber)
                .ToList();

            foreach (var r in combined)
            {
                detailRows.Add(new Dictionary<string, object>
                {
                    ["STT"] = dStt++,
                    ["Ngày chứng từ"] = r.Date.ToString("dd/MM/yyyy HH:mm"),
                    ["Loại nghiệp vụ"] = r.ActionType,
                    ["Số chứng từ"] = r.VoucherNumber,
                    ["Kho hàng"] = FormatWarehouseLabel(r.Warehouse),
                    ["Mã SKU"] = r.ProductSku,
                    ["Tên sản phẩm"] = r.ProductName,
                    ["ĐVT"] = r.Unit,
                    ["Loại đối tác"] = r.PartnerType,
                    ["Đối tác"] = r.Partner,
                    ["SL Nhập"] = r.InQty,
                    ["Đơn giá nhập"] = r.InPrice,
                    ["Thành tiền nhập"] = r.InAmt,
                    ["SL Xuất"] = r.OutQty,
                    ["Đơn giá xuất"] = r.OutPrice,
                    ["Doanh số xuất"] = r.OutAmt
                });
            }

            sheets["Chi_Tiet"] = detailRows;
        }
    }

    // ==========================================
    // 4. CASHFLOW REPORT (Thu - Chi)
    // ==========================================

    internal static async Task BuildInventoryReportAsync(
        Dictionary<string, object> sheets,
        ExportReportRequestDto request,
        List<TimeBucket> buckets,
        DateTime start,
        DateTime end,
        IUnitOfWork uow,
        CancellationToken ct)
    {
        var products = await uow.Products.GetForInventoryReportAsync(request.ProductIds, ct);

        var gb = (request.GroupBy ?? "product").ToLowerInvariant();
        var isWhRowGroup = gb == "warehouse_product";
        var isWhBreakdown = request.BreakdownByWarehouse && !isWhRowGroup;

        List<string> whs = new();
        if (request.Warehouses != null && request.Warehouses.Count > 0)
            whs = request.Warehouses.Distinct().OrderBy(w => w).ToList();
        else
            whs = new List<string> { "warehouse1", "warehouse2", "warehouse3" };

        if (whs.Count <= 1) isWhBreakdown = false;

        bool hasQty = request.IncludeQuantity;
        bool hasPrice = request.IncludePrice || request.IncludeAvgPrice;
        bool hasAmt = request.IncludeAmount || request.IncludeRevenue;
        if (!hasQty && !hasPrice && !hasAmt) hasQty = true;

        var bName = "Tồn kho hiện tại";
        var summaryRows = new List<Dictionary<string, object>>();

        decimal grandTotalStock = 0;
        decimal grandTotalValue = 0;
        var whTotals = whs.ToDictionary(w => w, _ => 0m);
        var whValueTotals = whs.ToDictionary(w => w, _ => 0m);

        if (isWhRowGroup)
        {
            int stt = 1;
            foreach (var w in whs)
            {
                var whLabel = FormatWarehouseLabel(w);
                foreach (var p in products)
                {
                    var (mainUnit, convRate, displayCost) = GetProductPrimaryUnitInfo(p);
                    var stBase = p.GetWarehouseStock(w);
                    var stInMain = ConvertBaseQtyToMainUnit(stBase, convRate);
                    var val = stBase * p.UnitCost;
                    grandTotalStock += stInMain;
                    grandTotalValue += val;

                    string status = "Bình thường";
                    if (stInMain <= 0)
                        status = stInMain < 0 ? "Âm kho" : "Hết hàng";
                    else if (p.ReorderPoint > 0 && stInMain <= p.ReorderPoint)
                        status = "Sắp hết";

                    var row = new Dictionary<string, object>
                    {
                        ["STT"] = stt++,
                        ["Kho"] = whLabel,
                        ["Mã SKU"] = p.Sku,
                        ["Tên sản phẩm"] = p.Name,
                        ["Danh mục"] = p.Category ?? "Mặc định",
                        ["ĐVT"] = mainUnit
                    };

                    if (hasQty) row[$"{bName} (Tồn kho)"] = stInMain;
                    if (hasPrice) row[$"{bName} (Đơn giá vốn)"] = displayCost;
                    if (hasAmt) row[$"{bName} (Giá trị tồn)"] = val;
                    row[$"{bName} (Trạng thái)"] = status;

                    summaryRows.Add(row);
                }
            }
        }
        else
        {
            for (int i = 0; i < products.Count; i++)
            {
                var p = products[i];
                var (mainUnit, convRate, displayCost) = GetProductPrimaryUnitInfo(p);
                var row = new Dictionary<string, object>
                {
                    ["STT"] = i + 1,
                    ["Mã SKU"] = p.Sku,
                    ["Tên sản phẩm"] = p.Name,
                    ["Danh mục"] = p.Category ?? "Mặc định",
                    ["ĐVT"] = mainUnit
                };

                decimal pStockBase = request.Warehouses != null && request.Warehouses.Count > 0
                    ? request.Warehouses.Sum(w => p.GetWarehouseStock(w))
                    : p.TotalStock;

                decimal pStockInMain = ConvertBaseQtyToMainUnit(pStockBase, convRate);
                decimal pValue = pStockBase * p.UnitCost;
                grandTotalStock += pStockInMain;
                grandTotalValue += pValue;

                if (isWhBreakdown)
                {
                    if (hasQty)
                    {
                        foreach (var w in whs)
                        {
                            var whLabel = FormatWarehouseLabel(w);
                            var stBase = p.GetWarehouseStock(w);
                            var stInMain = ConvertBaseQtyToMainUnit(stBase, convRate);
                            whTotals[w] += stInMain;
                            row[$"{bName} ({whLabel})"] = stInMain;
                        }
                        row[$"{bName} (Tổng tồn)"] = pStockInMain;
                    }
                    if (hasPrice)
                    {
                        row[$"{bName} (Đơn giá vốn)"] = displayCost;
                    }
                    if (hasAmt)
                    {
                        foreach (var w in whs)
                        {
                            var whLabel = FormatWarehouseLabel(w);
                            var stBase = p.GetWarehouseStock(w);
                            var valW = stBase * p.UnitCost;
                            whValueTotals[w] += valW;
                            row[$"{bName} Giá trị ({whLabel})"] = valW;
                        }
                        row[$"{bName} (Giá trị tồn)"] = pValue;
                    }
                }
                else
                {
                    if (hasQty) row[$"{bName} (Tồn kho)"] = pStockInMain;
                    if (hasPrice) row[$"{bName} (Đơn giá vốn)"] = displayCost;
                    if (hasAmt) row[$"{bName} (Giá trị tồn)"] = pValue;
                }

                string status = "Bình thường";
                if (pStockInMain <= 0)
                    status = pStockInMain < 0 ? "Âm kho" : "Hết hàng";
                else if (p.ReorderPoint > 0 && pStockInMain <= p.ReorderPoint)
                    status = "Sắp hết";

                row[$"{bName} (Trạng thái)"] = status;
                summaryRows.Add(row);
            }
        }

        // Grand total row
        var totalRow = new Dictionary<string, object>
        {
            ["STT"] = "TỔNG CỘNG"
        };
        if (isWhRowGroup) totalRow["Kho"] = "Tất cả kho";
        totalRow["Mã SKU"] = "";
        totalRow["Tên sản phẩm"] = $"{products.Count} sản phẩm";
        totalRow["Danh mục"] = "";
        totalRow["ĐVT"] = "";

        if (isWhBreakdown && !isWhRowGroup)
        {
            if (hasQty)
            {
                foreach (var w in whs)
                {
                    var whLabel = FormatWarehouseLabel(w);
                    totalRow[$"{bName} ({whLabel})"] = whTotals[w];
                }
                totalRow[$"{bName} (Tổng tồn)"] = grandTotalStock;
            }
            if (hasPrice)
            {
                totalRow[$"{bName} (Đơn giá vốn)"] = products.Count > 0 ? Math.Round(grandTotalValue / (grandTotalStock == 0 ? 1 : grandTotalStock), 0) : 0m;
            }
            if (hasAmt)
            {
                foreach (var w in whs)
                {
                    var whLabel = FormatWarehouseLabel(w);
                    totalRow[$"{bName} Giá trị ({whLabel})"] = whValueTotals[w];
                }
                totalRow[$"{bName} (Giá trị tồn)"] = grandTotalValue;
            }
        }
        else
        {
            if (hasQty) totalRow[$"{bName} (Tồn kho)"] = grandTotalStock;
            if (hasPrice)
            {
                totalRow[$"{bName} (Đơn giá vốn)"] = products.Count > 0 ? Math.Round(grandTotalValue / (grandTotalStock == 0 ? 1 : grandTotalStock), 0) : 0m;
            }
            if (hasAmt) totalRow[$"{bName} (Giá trị tồn)"] = grandTotalValue;
        }

        totalRow[$"{bName} (Trạng thái)"] = "";

        summaryRows.Add(totalRow);
        sheets["Ton_Kho_Hien_Tai"] = summaryRows;

        if (request.IncludeDetailSheet)
        {
            var detailRows = new List<Dictionary<string, object>>();
            int dIdx = 1;
            foreach (var p in products)
            {
                var (mainUnit, convRate, displayCost) = GetProductPrimaryUnitInfo(p);
                foreach (var w in whs)
                {
                    var stBase = p.GetWarehouseStock(w);
                    var stInMain = ConvertBaseQtyToMainUnit(stBase, convRate);
                    string stStatus = stInMain <= 0 ? (stInMain < 0 ? "Âm kho" : "Hết hàng") : (p.ReorderPoint > 0 && stInMain <= p.ReorderPoint ? "Sắp hết" : "Bình thường");
                    detailRows.Add(new Dictionary<string, object>
                    {
                        ["STT"] = dIdx++,
                        ["Kho hàng"] = FormatWarehouseLabel(w),
                        ["Mã SKU"] = p.Sku,
                        ["Tên sản phẩm"] = p.Name,
                        ["Danh mục"] = p.Category ?? "Mặc định",
                        ["ĐVT"] = mainUnit,
                        ["Số lượng tồn"] = stInMain,
                        ["Định mức tối thiểu"] = p.ReorderPoint,
                        ["Đơn giá vốn"] = displayCost,
                        ["Giá trị tồn"] = stBase * p.UnitCost,
                        ["Trạng thái"] = stStatus
                    });
                }
            }
            sheets["Chi_Tiet"] = detailRows;
        }
    }
}
