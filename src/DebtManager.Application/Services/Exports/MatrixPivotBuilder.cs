using System.Globalization;
using DebtManager.Application.DTOs.Exports;
using static DebtManager.Application.Services.Exports.ReportMetadataHelper;

namespace DebtManager.Application.Services.Exports;

internal static class MatrixPivotBuilder
{
    internal class StandardRecord
    {
        public DateTime Date { get; set; }
        public int ProductId { get; set; }
        public string ProductSku { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public int PartnerId { get; set; }
        public string PartnerCode { get; set; } = string.Empty;
        public string PartnerName { get; set; } = string.Empty;
        public int? EmployeeId { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public string Warehouse { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal Amount { get; set; }
        public decimal Price { get; set; }
    }

    internal static List<Dictionary<string, object>> GenerateStandardMatrixRows(
        List<StandardRecord> records,
        List<TimeBucket> buckets,
        string groupBy,
        bool includeQuantity,
        bool includeAmount,
        bool includeAvgPrice,
        string valueHeader,
        string partnerHeader,
        bool breakdownByWarehouse = false,
        List<string>? requestedWarehouses = null)
    {
        var rows = new List<Dictionary<string, object>>();
        var gb = (groupBy ?? "product").ToLowerInvariant();

        var isWhBreakdown = breakdownByWarehouse;
        List<string> whs = new();
        if (isWhBreakdown)
        {
            if (requestedWarehouses != null && requestedWarehouses.Count > 1)
            {
                whs = requestedWarehouses.Distinct().OrderBy(w => w).ToList();
            }
            else
            {
                whs = records.Select(r => r.Warehouse).Where(w => !string.IsNullOrEmpty(w)).Distinct().OrderBy(w => w).ToList();
            }
            if (whs.Count <= 1)
            {
                isWhBreakdown = false;
            }
        }

        var bucketQtyTotals = new decimal[buckets.Count];
        var bucketAmtTotals = new decimal[buckets.Count];
        decimal grandTotalQty = 0;
        decimal grandTotalAmt = 0;

        var bucketWhQtyTotals = new Dictionary<string, decimal>[buckets.Count];
        var bucketWhAmtTotals = new Dictionary<string, decimal>[buckets.Count];
        for (int b = 0; b < buckets.Count; b++)
        {
            bucketWhQtyTotals[b] = new Dictionary<string, decimal>();
            bucketWhAmtTotals[b] = new Dictionary<string, decimal>();
            foreach (var w in whs)
            {
                bucketWhQtyTotals[b][w] = 0;
                bucketWhAmtTotals[b][w] = 0;
            }
        }

        var grandTotalWhQty = new Dictionary<string, decimal>();
        var grandTotalWhAmt = new Dictionary<string, decimal>();
        foreach (var w in whs)
        {
            grandTotalWhQty[w] = 0;
            grandTotalWhAmt[w] = 0;
        }

        int stt = 1;

        void PopulateRowBucketMetrics(
            Dictionary<string, object> row,
            IEnumerable<StandardRecord> inBucket,
            TimeBucket bucket,
            int bIdx,
            ref decimal rowQty,
            ref decimal rowAmt,
            bool isSubRow = false)
        {
            decimal bQty = inBucket.Sum(r => r.Quantity);
            decimal bAmt = inBucket.Sum(r => r.Amount);

            rowQty += bQty;
            rowAmt += bAmt;

            if (!isSubRow)
            {
                bucketQtyTotals[bIdx] += bQty;
                bucketAmtTotals[bIdx] += bAmt;
            }

            if (isWhBreakdown)
            {
                if (includeQuantity)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        var q_w = inBucket.Where(r => r.Warehouse == w).Sum(r => r.Quantity);
                        if (!isSubRow) bucketWhQtyTotals[bIdx][w] += q_w;
                        row[$"{bucket.Header} SL ({label})"] = q_w;
                    }
                    row[$"{bucket.Header} (Tổng SL)"] = bQty;
                }
                if (includeAmount)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        var a_w = inBucket.Where(r => r.Warehouse == w).Sum(r => r.Amount);
                        if (!isSubRow) bucketWhAmtTotals[bIdx][w] += a_w;
                        row[$"{bucket.Header} ({label})"] = a_w;
                    }
                    row[$"{bucket.Header} (Tổng {valueHeader})"] = bAmt;
                }
                if (includeAvgPrice)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        var q_w = inBucket.Where(r => r.Warehouse == w).Sum(r => r.Quantity);
                        var a_w = inBucket.Where(r => r.Warehouse == w).Sum(r => r.Amount);
                        row[$"{bucket.Header} Giá ({label})"] = q_w > 0 ? Math.Round(a_w / q_w, 0) : 0;
                    }
                    row[$"{bucket.Header} (Đơn giá TB)"] = bQty > 0 ? Math.Round(bAmt / bQty, 0) : 0;
                }
            }
            else
            {
                if (includeQuantity) row[$"{bucket.Header} (SL)"] = bQty;
                if (includeAmount) row[$"{bucket.Header} ({valueHeader})"] = bAmt;
                if (includeAvgPrice)
                {
                    row[$"{bucket.Header} (Đơn giá TB)"] = bQty > 0 ? Math.Round(bAmt / bQty, 0) : 0;
                }
            }
        }

        void PopulateRowFinalTotals(
            Dictionary<string, object> row,
            IEnumerable<StandardRecord> groupRecords,
            decimal rowQty,
            decimal rowAmt,
            bool isSubRow = false)
        {
            if (isWhBreakdown)
            {
                if (includeQuantity)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        var tot_q_w = groupRecords.Where(r => r.Warehouse == w).Sum(r => r.Quantity);
                        if (!isSubRow) grandTotalWhQty[w] += tot_q_w;
                        row[$"Tổng SL ({label})"] = tot_q_w;
                    }
                    row["Tổng Số Lượng"] = rowQty;
                }
                if (includeAmount)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        var tot_a_w = groupRecords.Where(r => r.Warehouse == w).Sum(r => r.Amount);
                        if (!isSubRow) grandTotalWhAmt[w] += tot_a_w;
                        row[$"Tổng {valueHeader} ({label})"] = tot_a_w;
                    }
                    row[$"Tổng {valueHeader}"] = rowAmt;
                }
                if (includeAvgPrice)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        var tot_q_w = groupRecords.Where(r => r.Warehouse == w).Sum(r => r.Quantity);
                        var tot_a_w = groupRecords.Where(r => r.Warehouse == w).Sum(r => r.Amount);
                        row[$"Đơn giá TB ({label})"] = tot_q_w > 0 ? Math.Round(tot_a_w / tot_q_w, 0) : 0;
                    }
                    row["Đơn Giá TB Toàn Kỳ"] = rowQty > 0 ? Math.Round(rowAmt / rowQty, 0) : 0;
                }
            }
            else
            {
                if (includeQuantity) row["Tổng Số Lượng"] = rowQty;
                if (includeAmount) row[$"Tổng {valueHeader}"] = rowAmt;
                if (includeAvgPrice)
                {
                    row["Đơn Giá TB Toàn Kỳ"] = rowQty > 0 ? Math.Round(rowAmt / rowQty, 0) : 0;
                }
            }
        }

        if (gb == "employee")
        {
            var empGroups = records.GroupBy(r => (r.EmployeeId, r.EmployeeName))
                .OrderBy(g => g.Key.EmployeeName)
                .ToList();

            foreach (var g in empGroups)
            {
                var row = new Dictionary<string, object>
                {
                    ["STT"] = stt++,
                    ["Nhân viên phụ trách"] = string.IsNullOrWhiteSpace(g.Key.EmployeeName) ? "Chưa phân công" : g.Key.EmployeeName
                };

                decimal rowQty = 0;
                decimal rowAmt = 0;

                for (int b = 0; b < buckets.Count; b++)
                {
                    var bucket = buckets[b];
                    var inBucket = g.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                    PopulateRowBucketMetrics(row, inBucket, bucket, b, ref rowQty, ref rowAmt);
                }

                PopulateRowFinalTotals(row, g, rowQty, rowAmt);

                grandTotalQty += rowQty;
                grandTotalAmt += rowAmt;
                rows.Add(row);
            }
        }
        else if (gb == "employee_product")
        {
            var empGroups = records.GroupBy(r => (r.EmployeeId, r.EmployeeName))
                .OrderBy(g => g.Key.EmployeeName)
                .ToList();

            foreach (var eg in empGroups)
            {
                var empName = string.IsNullOrWhiteSpace(eg.Key.EmployeeName) ? "Chưa phân công" : eg.Key.EmployeeName;
                var pRow = new Dictionary<string, object>
                {
                    ["STT"] = stt++,
                    ["Nhân viên phụ trách"] = empName,
                    ["Mã SKU"] = "TẤT CẢ",
                    ["Tên sản phẩm"] = "(Tất cả SP)",
                    ["ĐVT"] = ""
                };

                decimal pQty = 0;
                decimal pAmt = 0;

                for (int b = 0; b < buckets.Count; b++)
                {
                    var bucket = buckets[b];
                    var inBucket = eg.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                    PopulateRowBucketMetrics(pRow, inBucket, bucket, b, ref pQty, ref pAmt);
                }

                PopulateRowFinalTotals(pRow, eg, pQty, pAmt);

                grandTotalQty += pQty;
                grandTotalAmt += pAmt;
                rows.Add(pRow);

                var prodSub = eg.GroupBy(r => (r.ProductId, r.ProductSku, r.ProductName, r.Unit)).OrderBy(g => g.Key.ProductSku);
                foreach (var sg in prodSub)
                {
                    var subRow = new Dictionary<string, object>
                    {
                        ["STT"] = "",
                        ["Nhân viên phụ trách"] = "",
                        ["Mã SKU"] = sg.Key.ProductSku,
                        ["Tên sản phẩm"] = $"↳ {sg.Key.ProductName}",
                        ["ĐVT"] = sg.Key.Unit
                    };

                    decimal sQty = 0;
                    decimal sAmt = 0;

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        var bucket = buckets[b];
                        var inBucket = sg.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                        PopulateRowBucketMetrics(subRow, inBucket, bucket, b, ref sQty, ref sAmt, isSubRow: true);
                    }

                    PopulateRowFinalTotals(subRow, sg, sQty, sAmt, isSubRow: true);
                    rows.Add(subRow);
                }
            }
        }
        else if (gb == "employee_partner")
        {
            var empGroups = records.GroupBy(r => (r.EmployeeId, r.EmployeeName))
                .OrderBy(g => g.Key.EmployeeName)
                .ToList();

            foreach (var eg in empGroups)
            {
                var empName = string.IsNullOrWhiteSpace(eg.Key.EmployeeName) ? "Chưa phân công" : eg.Key.EmployeeName;
                var pRow = new Dictionary<string, object>
                {
                    ["STT"] = stt++,
                    ["Nhân viên phụ trách"] = empName,
                    ["Mã đối tác"] = "TẤT CẢ",
                    [partnerHeader] = "(Tất cả KH)"
                };

                decimal pQty = 0;
                decimal pAmt = 0;

                for (int b = 0; b < buckets.Count; b++)
                {
                    var bucket = buckets[b];
                    var inBucket = eg.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                    PopulateRowBucketMetrics(pRow, inBucket, bucket, b, ref pQty, ref pAmt);
                }

                PopulateRowFinalTotals(pRow, eg, pQty, pAmt);

                grandTotalQty += pQty;
                grandTotalAmt += pAmt;
                rows.Add(pRow);

                var partnerSub = eg.GroupBy(r => (r.PartnerId, r.PartnerCode, r.PartnerName)).OrderBy(g => g.Key.PartnerCode);
                foreach (var sg in partnerSub)
                {
                    var subRow = new Dictionary<string, object>
                    {
                        ["STT"] = "",
                        ["Nhân viên phụ trách"] = "",
                        ["Mã đối tác"] = sg.Key.PartnerCode,
                        [partnerHeader] = $"↳ {sg.Key.PartnerName}"
                    };

                    decimal sQty = 0;
                    decimal sAmt = 0;

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        var bucket = buckets[b];
                        var inBucket = sg.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                        PopulateRowBucketMetrics(subRow, inBucket, bucket, b, ref sQty, ref sAmt, isSubRow: true);
                    }

                    PopulateRowFinalTotals(subRow, sg, sQty, sAmt, isSubRow: true);
                    rows.Add(subRow);
                }
            }
        }
        else if (gb == "partner")
        {
            var partnerGroups = records.GroupBy(r => (r.PartnerId, r.PartnerCode, r.PartnerName))
                .OrderBy(g => g.Key.PartnerCode)
                .ToList();

            foreach (var g in partnerGroups)
            {
                var row = new Dictionary<string, object>
                {
                    ["STT"] = stt++,
                    ["Mã đối tác"] = g.Key.PartnerCode,
                    [partnerHeader] = g.Key.PartnerName
                };

                decimal rowQty = 0;
                decimal rowAmt = 0;

                for (int b = 0; b < buckets.Count; b++)
                {
                    var bucket = buckets[b];
                    var inBucket = g.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                    PopulateRowBucketMetrics(row, inBucket, bucket, b, ref rowQty, ref rowAmt);
                }

                PopulateRowFinalTotals(row, g, rowQty, rowAmt);

                grandTotalQty += rowQty;
                grandTotalAmt += rowAmt;
                rows.Add(row);
            }
        }
        else if (gb == "product_partner")
        {
            var productGroups = records.GroupBy(r => (r.ProductId, r.ProductSku, r.ProductName, r.Unit))
                .OrderBy(g => g.Key.ProductSku)
                .ToList();

            foreach (var pg in productGroups)
            {
                var pRow = new Dictionary<string, object>
                {
                    ["STT"] = stt++,
                    ["Mã SKU"] = pg.Key.ProductSku,
                    ["Tên sản phẩm"] = pg.Key.ProductName,
                    ["ĐVT"] = pg.Key.Unit,
                    [partnerHeader] = "TẤT CẢ"
                };

                decimal pQty = 0;
                decimal pAmt = 0;

                for (int b = 0; b < buckets.Count; b++)
                {
                    var bucket = buckets[b];
                    var inBucket = pg.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                    PopulateRowBucketMetrics(pRow, inBucket, bucket, b, ref pQty, ref pAmt);
                }

                PopulateRowFinalTotals(pRow, pg, pQty, pAmt);

                grandTotalQty += pQty;
                grandTotalAmt += pAmt;
                rows.Add(pRow);

                // Sub-rows for each partner
                var partnerSubGroups = pg.GroupBy(r => (r.PartnerId, r.PartnerCode, r.PartnerName)).OrderBy(g => g.Key.PartnerCode);
                foreach (var sg in partnerSubGroups)
                {
                    var subRow = new Dictionary<string, object>
                    {
                        ["STT"] = "",
                        ["Mã SKU"] = "",
                        ["Tên sản phẩm"] = $"↳ {pg.Key.ProductName}",
                        ["ĐVT"] = pg.Key.Unit,
                        [partnerHeader] = $"{sg.Key.PartnerName} ({sg.Key.PartnerCode})"
                    };

                    decimal sQty = 0;
                    decimal sAmt = 0;

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        var bucket = buckets[b];
                        var inBucket = sg.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                        PopulateRowBucketMetrics(subRow, inBucket, bucket, b, ref sQty, ref sAmt, isSubRow: true);
                    }

                    PopulateRowFinalTotals(subRow, sg, sQty, sAmt, isSubRow: true);
                    rows.Add(subRow);
                }
            }
        }
        else if (gb == "partner_product")
        {
            var partnerGroups = records.GroupBy(r => (r.PartnerId, r.PartnerCode, r.PartnerName))
                .OrderBy(g => g.Key.PartnerCode)
                .ToList();

            foreach (var pg in partnerGroups)
            {
                var pRow = new Dictionary<string, object>
                {
                    ["STT"] = stt++,
                    ["Mã đối tác"] = pg.Key.PartnerCode,
                    [partnerHeader] = pg.Key.PartnerName,
                    ["Mã SKU"] = "TẤT CẢ",
                    ["Tên sản phẩm"] = "(Tất cả SP)",
                    ["ĐVT"] = ""
                };

                decimal pQty = 0;
                decimal pAmt = 0;

                for (int b = 0; b < buckets.Count; b++)
                {
                    var bucket = buckets[b];
                    var inBucket = pg.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                    PopulateRowBucketMetrics(pRow, inBucket, bucket, b, ref pQty, ref pAmt);
                }

                PopulateRowFinalTotals(pRow, pg, pQty, pAmt);

                grandTotalQty += pQty;
                grandTotalAmt += pAmt;
                rows.Add(pRow);

                // Sub-rows per product
                var prodSub = pg.GroupBy(r => (r.ProductId, r.ProductSku, r.ProductName, r.Unit)).OrderBy(g => g.Key.ProductSku);
                foreach (var sg in prodSub)
                {
                    var subRow = new Dictionary<string, object>
                    {
                        ["STT"] = "",
                        ["Mã đối tác"] = "",
                        [partnerHeader] = "",
                        ["Mã SKU"] = sg.Key.ProductSku,
                        ["Tên sản phẩm"] = $"↳ {sg.Key.ProductName}",
                        ["ĐVT"] = sg.Key.Unit
                    };

                    decimal sQty = 0;
                    decimal sAmt = 0;

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        var bucket = buckets[b];
                        var inBucket = sg.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                        PopulateRowBucketMetrics(subRow, inBucket, bucket, b, ref sQty, ref sAmt, isSubRow: true);
                    }

                    PopulateRowFinalTotals(subRow, sg, sQty, sAmt, isSubRow: true);
                    rows.Add(subRow);
                }
            }
        }
        else // default: "product" or "warehouse_product"
        {
            var isWh = gb == "warehouse_product";
            var prodGroups = records.GroupBy(r => (r.ProductId, r.ProductSku, r.ProductName, r.Unit, isWh ? r.Warehouse : ""))
                .OrderBy(g => isWh ? g.Key.Item5 : "")
                .ThenBy(g => g.Key.ProductSku)
                .ToList();

            foreach (var g in prodGroups)
            {
                var row = new Dictionary<string, object>
                {
                    ["STT"] = stt++,
                    ["Mã SKU"] = g.Key.ProductSku,
                    ["Tên sản phẩm"] = g.Key.ProductName,
                    ["ĐVT"] = g.Key.Unit
                };
                if (isWh) row["Kho"] = g.Key.Item5;

                decimal rowQty = 0;
                decimal rowAmt = 0;

                for (int b = 0; b < buckets.Count; b++)
                {
                    var bucket = buckets[b];
                    var inBucket = g.Where(r => r.Date >= bucket.Start && r.Date < bucket.EndExclusive);
                    PopulateRowBucketMetrics(row, inBucket, bucket, b, ref rowQty, ref rowAmt);
                }

                PopulateRowFinalTotals(row, g, rowQty, rowAmt);

                grandTotalQty += rowQty;
                grandTotalAmt += rowAmt;
                rows.Add(row);
            }
        }

        // Grand Total row
        var totalRow = new Dictionary<string, object>
        {
            ["STT"] = "TỔNG",
            ["Mã SKU"] = "CỘNG",
            ["Tên sản phẩm"] = $"Toàn bộ ({rows.Count} dòng)",
            ["ĐVT"] = ""
        };
        if (gb == "employee")
        {
            totalRow["Nhân viên phụ trách"] = $"Toàn bộ ({rows.Count} nhân viên)";
            totalRow.Remove("Mã SKU");
            totalRow.Remove("Tên sản phẩm");
            totalRow.Remove("ĐVT");
        }
        else if (gb == "employee_product")
        {
            totalRow["Nhân viên phụ trách"] = $"Toàn bộ ({rows.Count} dòng)";
            totalRow["Mã SKU"] = "";
            totalRow["Tên sản phẩm"] = "";
            totalRow["ĐVT"] = "";
        }
        else if (gb == "employee_partner")
        {
            totalRow["Nhân viên phụ trách"] = $"Toàn bộ ({rows.Count} dòng)";
            totalRow["Mã đối tác"] = "";
            totalRow[partnerHeader] = "";
            totalRow.Remove("Mã SKU");
            totalRow.Remove("Tên sản phẩm");
            totalRow.Remove("ĐVT");
        }
        else if (gb == "partner")
        {
            totalRow["Mã đối tác"] = "CỘNG";
            totalRow[partnerHeader] = $"Toàn bộ ({rows.Count} dòng)";
            totalRow.Remove("Mã SKU");
            totalRow.Remove("Tên sản phẩm");
            totalRow.Remove("ĐVT");
        }
        else if (gb == "partner_product")
        {
            totalRow["Mã đối tác"] = "CỘNG";
            totalRow[partnerHeader] = $"Toàn bộ ({rows.Count} dòng)";
            totalRow["Mã SKU"] = "";
            totalRow["Tên sản phẩm"] = "";
            totalRow["ĐVT"] = "";
        }
        else if (gb == "product_partner")
        {
            totalRow[partnerHeader] = "";
        }
        else if (gb == "warehouse_product")
        {
            totalRow["Kho"] = "";
        }

        for (int b = 0; b < buckets.Count; b++)
        {
            var bucket = buckets[b];
            if (isWhBreakdown)
            {
                if (includeQuantity)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        totalRow[$"{bucket.Header} SL ({label})"] = bucketWhQtyTotals[b][w];
                    }
                    totalRow[$"{bucket.Header} (Tổng SL)"] = bucketQtyTotals[b];
                }
                if (includeAmount)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        totalRow[$"{bucket.Header} ({label})"] = bucketWhAmtTotals[b][w];
                    }
                    totalRow[$"{bucket.Header} (Tổng {valueHeader})"] = bucketAmtTotals[b];
                }
                if (includeAvgPrice)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        var q_w = bucketWhQtyTotals[b][w];
                        var a_w = bucketWhAmtTotals[b][w];
                        totalRow[$"{bucket.Header} Giá ({label})"] = q_w > 0 ? Math.Round(a_w / q_w, 0) : 0;
                    }
                    totalRow[$"{bucket.Header} (Đơn giá TB)"] = bucketQtyTotals[b] > 0 ? Math.Round(bucketAmtTotals[b] / bucketQtyTotals[b], 0) : 0;
                }
            }
            else
            {
                if (includeQuantity) totalRow[$"{bucket.Header} (SL)"] = bucketQtyTotals[b];
                if (includeAmount) totalRow[$"{bucket.Header} ({valueHeader})"] = bucketAmtTotals[b];
                if (includeAvgPrice) totalRow[$"{bucket.Header} (Đơn giá TB)"] = bucketQtyTotals[b] > 0 ? Math.Round(bucketAmtTotals[b] / bucketQtyTotals[b], 0) : 0;
            }
        }

        if (isWhBreakdown)
        {
            if (includeQuantity)
            {
                foreach (var w in whs)
                {
                    var label = FormatWarehouseLabel(w);
                    totalRow[$"Tổng SL ({label})"] = grandTotalWhQty[w];
                }
                totalRow["Tổng Số Lượng"] = grandTotalQty;
            }
            if (includeAmount)
            {
                foreach (var w in whs)
                {
                    var label = FormatWarehouseLabel(w);
                    totalRow[$"Tổng {valueHeader} ({label})"] = grandTotalWhAmt[w];
                }
                totalRow[$"Tổng {valueHeader}"] = grandTotalAmt;
            }
            if (includeAvgPrice)
            {
                foreach (var w in whs)
                {
                    var label = FormatWarehouseLabel(w);
                    var q_w = grandTotalWhQty[w];
                    var a_w = grandTotalWhAmt[w];
                    totalRow[$"Đơn giá TB ({label})"] = q_w > 0 ? Math.Round(a_w / q_w, 0) : 0;
                }
                totalRow["Đơn Giá TB Toàn Kỳ"] = grandTotalQty > 0 ? Math.Round(grandTotalAmt / grandTotalQty, 0) : 0;
            }
        }
        else
        {
            if (includeQuantity) totalRow["Tổng Số Lượng"] = grandTotalQty;
            if (includeAmount) totalRow[$"Tổng {valueHeader}"] = grandTotalAmt;
            if (includeAvgPrice) totalRow["Đơn Giá TB Toàn Kỳ"] = grandTotalQty > 0 ? Math.Round(grandTotalAmt / grandTotalQty, 0) : 0;
        }

        rows.Add(totalRow);
        return rows;
    }

    // ==========================================
    // 6. INVENTORY REPORT (Tồn Kho Hiện Tại - Không kèm LS Nhập/Xuất)
    // ==========================================
}
