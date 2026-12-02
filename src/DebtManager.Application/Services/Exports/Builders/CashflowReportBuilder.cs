using System.Globalization;
using DebtManager.Application.DTOs.Exports;
using DebtManager.Application.Interfaces.Repositories;
using static DebtManager.Application.Services.Exports.ReportMetadataHelper;

namespace DebtManager.Application.Services.Exports.Builders;

internal static class CashflowReportBuilder
{
    internal static async Task BuildCashflowReportAsync(
        Dictionary<string, object> sheets,
        ExportReportRequestDto request,
        List<TimeBucket> buckets,
        DateTime start,
        DateTime end,
        IUnitOfWork uow,
        CancellationToken ct)
    {
        var receipts = await uow.Receipts.GetCashflowRecordsAsync(
            start, end, request.PartnerScope, request.CustomerIds, request.SupplierIds, ct);

        var payments = await uow.Payments.GetCashflowRecordsAsync(
            start, end, request.PartnerScope, request.CustomerIds, request.SupplierIds, ct);

        // Partner list
        var partners = receipts.Select(r => (r.IsCustomer, r.PartnerId, r.PartnerCode, r.PartnerName))
            .Concat(payments.Select(p => (p.IsCustomer, p.PartnerId, p.PartnerCode, p.PartnerName)))
            .Distinct()
            .OrderBy(p => p.IsCustomer ? 0 : 1)
            .ThenBy(p => p.PartnerCode)
            .ToList();

        var rows = new List<Dictionary<string, object>>();
        var totalThuByBucket = new decimal[buckets.Count];
        var totalChiByBucket = new decimal[buckets.Count];
        decimal grandTotalThu = 0;
        decimal grandTotalChi = 0;

        int stt = 1;
        foreach (var p in partners)
        {
            var row = new Dictionary<string, object>
            {
                ["STT"] = stt++,
                ["Loại đối tác"] = p.IsCustomer ? "Khách hàng" : "Nhà cung cấp",
                ["Mã đối tác"] = p.PartnerCode,
                ["Tên đối tác"] = p.PartnerName
            };

            decimal rowThu = 0;
            decimal rowChi = 0;

            for (int b = 0; b < buckets.Count; b++)
            {
                var bucket = buckets[b];
                var thu = receipts
                    .Where(r => r.IsCustomer == p.IsCustomer && r.PartnerId == p.PartnerId && r.Date >= bucket.Start && r.Date < bucket.EndExclusive)
                    .Sum(r => r.Amount);
                var chi = payments
                    .Where(pay => pay.IsCustomer == p.IsCustomer && pay.PartnerId == p.PartnerId && pay.Date >= bucket.Start && pay.Date < bucket.EndExclusive)
                    .Sum(pay => pay.Amount);

                rowThu += thu;
                rowChi += chi;
                totalThuByBucket[b] += thu;
                totalChiByBucket[b] += chi;

                row[$"{bucket.Header} (Thu)"] = thu;
                row[$"{bucket.Header} (Chi)"] = chi;
                row[$"{bucket.Header} (Ròng)"] = thu - chi;
            }

            row["Tổng Thu"] = rowThu;
            row["Tổng Chi"] = rowChi;
            row["Ròng Toàn Kỳ"] = rowThu - rowChi;

            grandTotalThu += rowThu;
            grandTotalChi += rowChi;
            rows.Add(row);
        }

        // Summary row
        var totalRow = new Dictionary<string, object>
        {
            ["STT"] = "TỔNG",
            ["Loại đối tác"] = "CỘNG",
            ["Mã đối tác"] = "",
            ["Tên đối tác"] = $"Toàn bộ ({partners.Count} đối tác)"
        };

        for (int b = 0; b < buckets.Count; b++)
        {
            var bucket = buckets[b];
            totalRow[$"{bucket.Header} (Thu)"] = totalThuByBucket[b];
            totalRow[$"{bucket.Header} (Chi)"] = totalChiByBucket[b];
            totalRow[$"{bucket.Header} (Ròng)"] = totalThuByBucket[b] - totalChiByBucket[b];
        }

        totalRow["Tổng Thu"] = grandTotalThu;
        totalRow["Tổng Chi"] = grandTotalChi;
        totalRow["Ròng Toàn Kỳ"] = grandTotalThu - grandTotalChi;
        rows.Add(totalRow);

        sheets["Thu_Chi"] = rows;

        if (request.IncludeDetailSheet)
        {
            var detailRows = new List<Dictionary<string, object>>();
            int dStt = 1;

            var recRecords = receipts.Select(r => new
            {
                r.Date,
                VoucherType = "Phiếu thu",
                VoucherNumber = r.ReceiptNumber,
                PartnerType = r.IsCustomer ? "Khách hàng" : "Nhà cung cấp",
                r.PartnerCode,
                r.PartnerName,
                Method = FormatPaymentMethod(r.Method),
                Thu = r.Amount,
                Chi = 0m,
                r.Notes
            });

            var payRecords = payments.Select(p => new
            {
                p.Date,
                VoucherType = "Phiếu chi",
                VoucherNumber = p.PaymentNumber,
                PartnerType = p.IsCustomer ? "Khách hàng" : "Nhà cung cấp",
                p.PartnerCode,
                p.PartnerName,
                Method = FormatPaymentMethod(p.Method),
                Thu = 0m,
                Chi = p.Amount,
                p.Notes
            });

            var combined = recRecords.Concat(payRecords)
                .OrderBy(c => c.Date)
                .ThenBy(c => c.VoucherNumber)
                .ToList();

            foreach (var c in combined)
            {
                detailRows.Add(new Dictionary<string, object>
                {
                    ["STT"] = dStt++,
                    ["Ngày ghi nhận"] = c.Date.ToString("dd/MM/yyyy HH:mm"),
                    ["Loại chứng từ"] = c.VoucherType,
                    ["Số phiếu"] = c.VoucherNumber,
                    ["Loại đối tác"] = c.PartnerType,
                    ["Mã đối tác"] = c.PartnerCode,
                    ["Tên đối tác"] = c.PartnerName,
                    ["Phương thức"] = c.Method,
                    ["Tiền thu (VNĐ)"] = c.Thu,
                    ["Tiền chi (VNĐ)"] = c.Chi,
                    ["Ghi chú / Diễn giải"] = c.Notes ?? ""
                });
            }

            sheets["Chi_Tiet"] = detailRows;
        }
    }

    // ==========================================
    // 5. DEBT REPORT (Công Nợ Theo Kỳ)
    // ==========================================
}
