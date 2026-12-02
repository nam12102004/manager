using System.Globalization;
using DebtManager.Application.DTOs.Exports;
using DebtManager.Application.Interfaces.Repositories;
using static DebtManager.Application.Services.Exports.ReportMetadataHelper;

namespace DebtManager.Application.Services.Exports.Builders;

internal static class DebtReportBuilder
{
    internal static async Task BuildDebtReportAsync(
        Dictionary<string, object> sheets,
        ExportReportRequestDto request,
        List<TimeBucket> buckets,
        DateTime start,
        DateTime end,
        IUnitOfWork uow,
        CancellationToken ct)
    {
        var rows = new List<Dictionary<string, object>>();
        var detailRows = new List<Dictionary<string, object>>();
        int stt = 1;

        var totalDauKy = 0m;
        var totalCuoiKy = 0m;

        var totalDauKyByBucket = new decimal[buckets.Count];
        var totalCuoiKyByBucket = new decimal[buckets.Count];

        // Debt calculation mode: "from_beginning" (mặc định - công nợ từ đầu) hoặc "in_period" (chỉ tính phát sinh trong khoảng thời gian lọc)
        var isFromBeginning = !string.Equals(request.DebtMode, "in_period", StringComparison.OrdinalIgnoreCase);

        var activeWarehouses = (request.Warehouses ?? new List<string>())
            .Where(w => !string.IsNullOrWhiteSpace(w) && !w.Equals("all", StringComparison.OrdinalIgnoreCase))
            .Select(w => w.Trim().ToLower())
            .Distinct()
            .ToList();

        var isWhBreakdown = request.BreakdownByWarehouse;
        List<string> whList = new();
        if (isWhBreakdown)
        {
            if (activeWarehouses.Count > 1)
            {
                whList = activeWarehouses.OrderBy(w => w).ToList();
            }
            else
            {
                whList = new List<string> { "warehouse1", "warehouse2", "warehouse3" };
            }
        }
        else if (activeWarehouses.Count > 0)
        {
            whList = activeWarehouses;
        }

        bool isWhFiltered = !isWhBreakdown && activeWarehouses.Count > 0;

        var whTotalDauKy = whList.ToDictionary(w => w, _ => 0m);
        var whTotalCuoiKy = whList.ToDictionary(w => w, _ => 0m);
        var whTotalDauKyByBucket = whList.ToDictionary(w => w, _ => new decimal[buckets.Count]);
        var whTotalCuoiKyByBucket = whList.ToDictionary(w => w, _ => new decimal[buckets.Count]);

        // Process Customers if in scope
        if (request.PartnerScope != "supplier")
        {
            var customers = await uow.Customers.GetAllWithDebtsAsync(request.CustomerIds, asNoTracking: true, ct);
            var customerIds = customers.Select(c => c.Id).ToList();

            var custWhFilter = isWhFiltered
                ? activeWarehouses
                : (isWhBreakdown && whList.Count > 0 ? whList : null);

            var allCustHistoriesAfterStart = customerIds.Count == 0
                ? new List<Domain.Entities.CustomerDebtHistory>()
                : await uow.CustomerDebtHistories.GetFromDateAsync(start, customerIds, custWhFilter, ct);

            var custHistoriesByCustomer = allCustHistoriesAfterStart
                .GroupBy(h => h.CustomerId)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var c in customers)
            {
                var historiesAfterStart = custHistoriesByCustomer.TryGetValue(c.Id, out var chList) ? chList : new();
                var inPeriodHistories = historiesAfterStart.Where(h => h.CreatedAt < end).ToList();

                if (isWhBreakdown)
                {
                    var whDauKy = new Dictionary<string, decimal>();
                    var whCuoiKy = new Dictionary<string, decimal>();
                    var whBucketDk = new Dictionary<string, decimal[]>();
                    var whBucketCk = new Dictionary<string, decimal[]>();

                    decimal totDauKy = 0m;
                    decimal totCuoiKy = 0m;
                    var totBucketDk = new decimal[buckets.Count];
                    var totBucketCk = new decimal[buckets.Count];

                    foreach (var w in whList)
                    {
                        var wKey = w.ToLower();
                        var wHistoriesAfterStart = historiesAfterStart.Where(h => (h.Warehouse ?? "").ToLower() == wKey).ToList();
                        var wInPeriod = inPeriodHistories.Where(h => (h.Warehouse ?? "").ToLower() == wKey).ToList();

                        decimal wCurrentDebt = c.WarehouseDebts?.FirstOrDefault(wd => wd.Warehouse.ToLower() == wKey)?.Debt ?? 0m;
                        decimal wDk = isFromBeginning ? (wCurrentDebt - wHistoriesAfterStart.Sum(h => h.Delta)) : 0m;

                        whDauKy[w] = wDk;
                        totDauKy += wDk;
                        whTotalDauKy[w] += wDk;

                        decimal runningBal = wDk;
                        var bDkArr = new decimal[buckets.Count];
                        var bCkArr = new decimal[buckets.Count];

                        for (int b = 0; b < buckets.Count; b++)
                        {
                            var bucket = buckets[b];
                            var inBucket = wInPeriod.Where(h => h.CreatedAt >= bucket.Start && h.CreatedAt < bucket.EndExclusive).ToList();

                            decimal bTang = inBucket.Where(h => h.Delta > 0).Sum(h => h.Delta);
                            decimal bGiam = inBucket.Where(h => h.Delta < 0).Sum(h => Math.Abs(h.Delta));

                            bDkArr[b] = runningBal;
                            bCkArr[b] = runningBal + bTang - bGiam;
                            runningBal = bCkArr[b];

                            totBucketDk[b] += bDkArr[b];
                            totBucketCk[b] += bCkArr[b];
                            whTotalDauKyByBucket[w][b] += bDkArr[b];
                            whTotalCuoiKyByBucket[w][b] += bCkArr[b];
                        }

                        whBucketDk[w] = bDkArr;
                        whBucketCk[w] = bCkArr;

                        decimal wCk = wDk + wInPeriod.Sum(h => h.Delta);
                        whCuoiKy[w] = wCk;
                        totCuoiKy += wCk;
                        whTotalCuoiKy[w] += wCk;
                    }

                    if (!request.IncludeZeroRows && totDauKy == 0 && totCuoiKy == 0 && inPeriodHistories.Count == 0)
                    {
                        continue;
                    }

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        totalDauKyByBucket[b] += totBucketDk[b];
                        totalCuoiKyByBucket[b] += totBucketCk[b];
                    }
                    totalDauKy += totDauKy;
                    totalCuoiKy += totCuoiKy;

                    var row = new Dictionary<string, object>
                    {
                        ["STT"] = stt++,
                        ["Loại"] = "Khách hàng",
                        ["Mã"] = c.Code,
                        ["Tên đối tác"] = c.Name
                    };

                    if (buckets.Count <= 1)
                    {
                        foreach (var w in whList)
                        {
                            var label = FormatWarehouseLabel(w);
                            row[$"{label} (ĐK)"] = whDauKy[w];
                            row[$"{label} (CK)"] = whCuoiKy[w];
                        }
                        row["Tổng ĐK"] = totDauKy;
                        row["Tổng CK"] = totCuoiKy;
                    }
                    else
                    {
                        for (int b = 0; b < buckets.Count; b++)
                        {
                            var bucket = buckets[b];
                            foreach (var w in whList)
                            {
                                var label = FormatWarehouseLabel(w);
                                row[$"{bucket.Header} - {label} (ĐK)"] = whBucketDk[w][b];
                                row[$"{bucket.Header} - {label} (CK)"] = whBucketCk[w][b];
                            }
                            row[$"{bucket.Header} (Tổng ĐK)"] = totBucketDk[b];
                            row[$"{bucket.Header} (Tổng CK)"] = totBucketCk[b];
                        }

                        foreach (var w in whList)
                        {
                            var label = FormatWarehouseLabel(w);
                            row[$"Tổng {label} (ĐK)"] = whDauKy[w];
                            row[$"Tổng {label} (CK)"] = whCuoiKy[w];
                        }
                        row["Tổng ĐK Toàn Kỳ"] = totDauKy;
                        row["Tổng CK Toàn Kỳ"] = totCuoiKy;
                    }

                    rows.Add(row);
                }
                else
                {
                    decimal currentDebt = isWhFiltered
                        ? (c.WarehouseDebts?.Where(w => activeWarehouses.Contains(w.Warehouse.ToLower())).Sum(w => w.Debt) ?? 0m)
                        : c.Debt;

                    decimal dauKy = isFromBeginning ? (currentDebt - historiesAfterStart.Sum(h => h.Delta)) : 0m;

                    decimal rowTang = 0;
                    decimal rowGiam = 0;
                    decimal runningBal = dauKy;

                    var bucketData = new Dictionary<string, object>();
                    var bucketDk = new decimal[buckets.Count];
                    var bucketCk = new decimal[buckets.Count];

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        var bucket = buckets[b];
                        var inBucket = inPeriodHistories.Where(h => h.CreatedAt >= bucket.Start && h.CreatedAt < bucket.EndExclusive).ToList();

                        decimal bTang = inBucket.Where(h => h.Delta > 0).Sum(h => h.Delta);
                        decimal bGiam = inBucket.Where(h => h.Delta < 0).Sum(h => Math.Abs(h.Delta));

                        rowTang += bTang;
                        rowGiam += bGiam;

                        decimal bDk = runningBal;
                        decimal bCk = bDk + bTang - bGiam;
                        runningBal = bCk;

                        bucketDk[b] = bDk;
                        bucketCk[b] = bCk;

                        bucketData[$"{bucket.Header} (ĐK)"] = bDk;
                        bucketData[$"{bucket.Header} (CK)"] = bCk;
                    }

                    decimal cuoiKy = dauKy + inPeriodHistories.Sum(h => h.Delta);

                    if (!request.IncludeZeroRows && dauKy == 0 && rowTang == 0 && rowGiam == 0 && cuoiKy == 0)
                    {
                        continue;
                    }

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        totalDauKyByBucket[b] += bucketDk[b];
                        totalCuoiKyByBucket[b] += bucketCk[b];
                    }

                    var row = new Dictionary<string, object>
                    {
                        ["STT"] = stt++,
                        ["Loại"] = "Khách hàng",
                        ["Mã"] = c.Code,
                        ["Tên đối tác"] = c.Name,
                        ["Kho"] = isWhFiltered ? FormatWarehouseLabel(activeWarehouses[0]) : "Tất cả kho"
                    };

                    foreach (var kvp in bucketData) row[kvp.Key] = kvp.Value;

                    row["Tổng ĐK"] = dauKy;
                    row["Tổng CK"] = cuoiKy;

                    totalDauKy += dauKy;
                    totalCuoiKy += cuoiKy;
                    rows.Add(row);
                }

                // Detail sheet items
                if (request.IncludeDetailSheet)
                {
                    foreach (var h in inPeriodHistories)
                    {
                        var reasonDesc = string.IsNullOrWhiteSpace(h.Note)
                            ? (h.Reason ?? "")
                            : (string.IsNullOrWhiteSpace(h.Reason) ? h.Note : $"{h.Reason} - {h.Note}");

                        detailRows.Add(new Dictionary<string, object>
                        {
                            ["_rawDate"] = h.CreatedAt,
                            ["STT"] = 0,
                            ["Thời gian"] = h.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                            ["Kho"] = FormatWarehouseLabel(h.Warehouse ?? ""),
                            ["Loại đối tác"] = "Khách hàng",
                            ["Mã đối tác"] = c.Code,
                            ["Tên đối tác"] = c.Name,
                            ["Loại chứng từ"] = FormatSourceType(h.SourceType),
                            ["Số chứng từ"] = h.ReferenceId ?? "",
                            ["Diễn giải"] = reasonDesc,
                            ["Nợ tăng (VNĐ)"] = h.Delta > 0 ? h.Delta : 0,
                            ["Nợ giảm (VNĐ)"] = h.Delta < 0 ? Math.Abs(h.Delta) : 0,
                            ["Dư nợ sau GD (VNĐ)"] = h.AfterDebt
                        });
                    }
                }
            }
        }

        // Process Suppliers if in scope
        if (request.PartnerScope != "customer")
        {
            var suppliers = await uow.Suppliers.GetAllWithDebtsAsync(request.SupplierIds, asNoTracking: true, ct);
            var supplierIds = suppliers.Select(s => s.Id).ToList();

            var suppWhFilter = isWhFiltered
                ? activeWarehouses
                : (isWhBreakdown && whList.Count > 0 ? whList : null);

            var allSuppHistoriesAfterStart = supplierIds.Count == 0
                ? new List<Domain.Entities.SupplierDebtHistory>()
                : await uow.SupplierDebtHistories.GetFromDateAsync(start, supplierIds, suppWhFilter, ct);

            var suppHistoriesBySupplier = allSuppHistoriesAfterStart
                .GroupBy(h => h.SupplierId)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var s in suppliers)
            {
                var historiesAfterStart = suppHistoriesBySupplier.TryGetValue(s.Id, out var shList) ? shList : new();
                var inPeriodHistories = historiesAfterStart.Where(h => h.CreatedAt < end).ToList();

                if (isWhBreakdown)
                {
                    var whDauKy = new Dictionary<string, decimal>();
                    var whCuoiKy = new Dictionary<string, decimal>();
                    var whBucketDk = new Dictionary<string, decimal[]>();
                    var whBucketCk = new Dictionary<string, decimal[]>();

                    decimal totDauKy = 0m;
                    decimal totCuoiKy = 0m;
                    var totBucketDk = new decimal[buckets.Count];
                    var totBucketCk = new decimal[buckets.Count];

                    foreach (var w in whList)
                    {
                        var wKey = w.ToLower();
                        var wHistoriesAfterStart = historiesAfterStart.Where(h => (h.Warehouse ?? "").ToLower() == wKey).ToList();
                        var wInPeriod = inPeriodHistories.Where(h => (h.Warehouse ?? "").ToLower() == wKey).ToList();

                        decimal wCurrentDebt = s.WarehouseDebts?.FirstOrDefault(wd => wd.Warehouse.ToLower() == wKey)?.Debt ?? 0m;
                        decimal wDk = isFromBeginning ? (wCurrentDebt - wHistoriesAfterStart.Sum(h => h.Delta)) : 0m;

                        whDauKy[w] = wDk;
                        totDauKy += wDk;
                        whTotalDauKy[w] += wDk;

                        decimal runningBal = wDk;
                        var bDkArr = new decimal[buckets.Count];
                        var bCkArr = new decimal[buckets.Count];

                        for (int b = 0; b < buckets.Count; b++)
                        {
                            var bucket = buckets[b];
                            var inBucket = wInPeriod.Where(h => h.CreatedAt >= bucket.Start && h.CreatedAt < bucket.EndExclusive).ToList();

                            // NCC: Delta < 0 là nhập hàng chưa trả tiền (Phát sinh TĂNG nợ phải trả)
                            decimal bTang = inBucket.Where(h => h.Delta < 0).Sum(h => Math.Abs(h.Delta));
                            // NCC: Delta > 0 là phiếu chi trả tiền (Phát sinh GIẢM nợ phải trả)
                            decimal bGiam = inBucket.Where(h => h.Delta > 0).Sum(h => h.Delta);

                            bDkArr[b] = runningBal;
                            bCkArr[b] = runningBal + inBucket.Sum(h => h.Delta);
                            runningBal = bCkArr[b];

                            totBucketDk[b] += bDkArr[b];
                            totBucketCk[b] += bCkArr[b];
                            whTotalDauKyByBucket[w][b] += bDkArr[b];
                            whTotalCuoiKyByBucket[w][b] += bCkArr[b];
                        }

                        whBucketDk[w] = bDkArr;
                        whBucketCk[w] = bCkArr;

                        decimal wCk = wDk + wInPeriod.Sum(h => h.Delta);
                        whCuoiKy[w] = wCk;
                        totCuoiKy += wCk;
                        whTotalCuoiKy[w] += wCk;
                    }

                    if (!request.IncludeZeroRows && totDauKy == 0 && totCuoiKy == 0 && inPeriodHistories.Count == 0)
                    {
                        continue;
                    }

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        totalDauKyByBucket[b] += totBucketDk[b];
                        totalCuoiKyByBucket[b] += totBucketCk[b];
                    }
                    totalDauKy += totDauKy;
                    totalCuoiKy += totCuoiKy;

                    var row = new Dictionary<string, object>
                    {
                        ["STT"] = stt++,
                        ["Loại"] = "Nhà cung cấp",
                        ["Mã"] = s.Code,
                        ["Tên đối tác"] = s.Name
                    };

                    if (buckets.Count <= 1)
                    {
                        foreach (var w in whList)
                        {
                            var label = FormatWarehouseLabel(w);
                            row[$"{label} (ĐK)"] = whDauKy[w];
                            row[$"{label} (CK)"] = whCuoiKy[w];
                        }
                        row["Tổng ĐK"] = totDauKy;
                        row["Tổng CK"] = totCuoiKy;
                    }
                    else
                    {
                        for (int b = 0; b < buckets.Count; b++)
                        {
                            var bucket = buckets[b];
                            foreach (var w in whList)
                            {
                                var label = FormatWarehouseLabel(w);
                                row[$"{bucket.Header} - {label} (ĐK)"] = whBucketDk[w][b];
                                row[$"{bucket.Header} - {label} (CK)"] = whBucketCk[w][b];
                            }
                            row[$"{bucket.Header} (Tổng ĐK)"] = totBucketDk[b];
                            row[$"{bucket.Header} (Tổng CK)"] = totBucketCk[b];
                        }

                        foreach (var w in whList)
                        {
                            var label = FormatWarehouseLabel(w);
                            row[$"Tổng {label} (ĐK)"] = whDauKy[w];
                            row[$"Tổng {label} (CK)"] = whCuoiKy[w];
                        }
                        row["Tổng ĐK Toàn Kỳ"] = totDauKy;
                        row["Tổng CK Toàn Kỳ"] = totCuoiKy;
                    }

                    rows.Add(row);
                }
                else
                {
                    decimal currentDebt = isWhFiltered
                        ? (s.WarehouseDebts?.Where(w => activeWarehouses.Contains(w.Warehouse.ToLower())).Sum(w => w.Debt) ?? 0m)
                        : s.Debt;

                    decimal dauKy = isFromBeginning ? (currentDebt - historiesAfterStart.Sum(h => h.Delta)) : 0m;

                    decimal rowTang = 0;
                    decimal rowGiam = 0;
                    decimal runningBal = dauKy;

                    var bucketData = new Dictionary<string, object>();
                    var bucketDk = new decimal[buckets.Count];
                    var bucketCk = new decimal[buckets.Count];

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        var bucket = buckets[b];
                        var inBucket = inPeriodHistories.Where(h => h.CreatedAt >= bucket.Start && h.CreatedAt < bucket.EndExclusive).ToList();

                        // NCC: Delta < 0 là nhập hàng chưa trả tiền (Phát sinh TĂNG nợ phải trả)
                        decimal bTang = inBucket.Where(h => h.Delta < 0).Sum(h => Math.Abs(h.Delta));
                        // NCC: Delta > 0 là phiếu chi trả tiền (Phát sinh GIẢM nợ phải trả)
                        decimal bGiam = inBucket.Where(h => h.Delta > 0).Sum(h => h.Delta);

                        rowTang += bTang;
                        rowGiam += bGiam;

                        decimal bDk = runningBal;
                        decimal bCk = bDk + inBucket.Sum(h => h.Delta);
                        runningBal = bCk;

                        bucketDk[b] = bDk;
                        bucketCk[b] = bCk;

                        bucketData[$"{bucket.Header} (ĐK)"] = bDk;
                        bucketData[$"{bucket.Header} (CK)"] = bCk;
                    }

                    decimal cuoiKy = dauKy + inPeriodHistories.Sum(h => h.Delta);

                    if (!request.IncludeZeroRows && dauKy == 0 && rowTang == 0 && rowGiam == 0 && cuoiKy == 0)
                    {
                        continue;
                    }

                    for (int b = 0; b < buckets.Count; b++)
                    {
                        totalDauKyByBucket[b] += bucketDk[b];
                        totalCuoiKyByBucket[b] += bucketCk[b];
                    }

                    var row = new Dictionary<string, object>
                    {
                        ["STT"] = stt++,
                        ["Loại"] = "Nhà cung cấp",
                        ["Mã"] = s.Code,
                        ["Tên đối tác"] = s.Name,
                        ["Kho"] = isWhFiltered ? FormatWarehouseLabel(activeWarehouses[0]) : "Tất cả kho"
                    };

                    foreach (var kvp in bucketData) row[kvp.Key] = kvp.Value;

                    row["Tổng ĐK"] = dauKy;
                    row["Tổng CK"] = cuoiKy;

                    totalDauKy += dauKy;
                    totalCuoiKy += cuoiKy;
                    rows.Add(row);
                }

                // Detail sheet items
                if (request.IncludeDetailSheet)
                {
                    foreach (var h in inPeriodHistories)
                    {
                        var reasonDesc = string.IsNullOrWhiteSpace(h.Note)
                            ? (h.Reason ?? "")
                            : (string.IsNullOrWhiteSpace(h.Reason) ? h.Note : $"{h.Reason} - {h.Note}");

                        detailRows.Add(new Dictionary<string, object>
                        {
                            ["_rawDate"] = h.CreatedAt,
                            ["STT"] = 0,
                            ["Thời gian"] = h.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                            ["Kho"] = FormatWarehouseLabel(h.Warehouse ?? ""),
                            ["Loại đối tác"] = "Nhà cung cấp",
                            ["Mã đối tác"] = s.Code,
                            ["Tên đối tác"] = s.Name,
                            ["Loại chứng từ"] = FormatSourceType(h.SourceType),
                            ["Số chứng từ"] = h.ReferenceId ?? "",
                            ["Diễn giải"] = reasonDesc,
                            ["Nợ tăng (VNĐ)"] = h.Delta < 0 ? Math.Abs(h.Delta) : 0,
                            ["Nợ giảm (VNĐ)"] = h.Delta > 0 ? h.Delta : 0,
                            ["Dư nợ sau GD (VNĐ)"] = h.AfterDebt
                        });
                    }
                }
            }
        }

        // Summary row
        var totalRow = new Dictionary<string, object>
        {
            ["STT"] = "TỔNG",
            ["Loại"] = "CỘNG",
            ["Mã"] = "",
            ["Tên đối tác"] = $"Toàn bộ ({rows.Count} đối tác)"
        };

        if (isWhBreakdown)
        {
            if (buckets.Count <= 1)
            {
                foreach (var w in whList)
                {
                    var label = FormatWarehouseLabel(w);
                    totalRow[$"{label} (ĐK)"] = whTotalDauKy[w];
                    totalRow[$"{label} (CK)"] = whTotalCuoiKy[w];
                }
                totalRow["Tổng ĐK"] = totalDauKy;
                totalRow["Tổng CK"] = totalCuoiKy;
            }
            else
            {
                for (int b = 0; b < buckets.Count; b++)
                {
                    var bucket = buckets[b];
                    foreach (var w in whList)
                    {
                        var label = FormatWarehouseLabel(w);
                        totalRow[$"{bucket.Header} - {label} (ĐK)"] = whTotalDauKyByBucket[w][b];
                        totalRow[$"{bucket.Header} - {label} (CK)"] = whTotalCuoiKyByBucket[w][b];
                    }
                    totalRow[$"{bucket.Header} (Tổng ĐK)"] = totalDauKyByBucket[b];
                    totalRow[$"{bucket.Header} (Tổng CK)"] = totalCuoiKyByBucket[b];
                }

                foreach (var w in whList)
                {
                    var label = FormatWarehouseLabel(w);
                    totalRow[$"Tổng {label} (ĐK)"] = whTotalDauKy[w];
                    totalRow[$"Tổng {label} (CK)"] = whTotalCuoiKy[w];
                }
                totalRow["Tổng ĐK Toàn Kỳ"] = totalDauKy;
                totalRow["Tổng CK Toàn Kỳ"] = totalCuoiKy;
            }
        }
        else
        {
            totalRow["Kho"] = isWhFiltered ? FormatWarehouseLabel(activeWarehouses[0]) : "Tất cả kho";
            for (int b = 0; b < buckets.Count; b++)
            {
                var bucket = buckets[b];
                totalRow[$"{bucket.Header} (ĐK)"] = totalDauKyByBucket[b];
                totalRow[$"{bucket.Header} (CK)"] = totalCuoiKyByBucket[b];
            }
            totalRow["Tổng ĐK"] = totalDauKy;
            totalRow["Tổng CK"] = totalCuoiKy;
        }

        rows.Add(totalRow);

        var sheetTitle = isFromBeginning ? "Cong_No_Tu_Dau" : "Cong_No_Phat_Sinh";
        sheets[sheetTitle] = rows;

        if (request.IncludeDetailSheet)
        {
            var sortedDetail = detailRows
                .OrderBy(d => (DateTime)d["_rawDate"])
                .Select((d, idx) =>
                {
                    d["STT"] = idx + 1;
                    d.Remove("_rawDate");
                    return d;
                })
                .ToList();

            sheets["Chi_Tiet"] = sortedDetail;
        }
    }

}
