using System.Globalization;
using DebtManager.Application.DTOs.Exports;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Services.Exports.Builders;
using static DebtManager.Application.Services.Exports.ReportMetadataHelper;
using Microsoft.Extensions.DependencyInjection;
using MiniExcelLibs;

namespace DebtManager.Application.Services.Exports;

public class ReportExportEngine
{
    private readonly IExportJobManager _jobManager;
    private readonly IBackgroundTaskQueue _queue;

    public ReportExportEngine(IExportJobManager jobManager, IBackgroundTaskQueue queue)
    {
        _jobManager = jobManager;
        _queue = queue;
    }

    public string StartExport(ExportReportRequestDto request)
    {
        request.ProductIds ??= new();
        request.CustomerIds ??= new();
        request.SupplierIds ??= new();
        request.Warehouses ??= new();
        request.EmployeeIds ??= new();

        var reportTitle = GetReportTitle(request);
        var jobId = _jobManager.CreateJob($"Đang khởi tạo {reportTitle}...");

        _queue.QueueBackgroundWorkItemAsync(async (sp, ct) =>
        {
            try
            {
                var uow = sp.GetRequiredService<IUnitOfWork>();
                var tempDir = Path.Combine(Path.GetTempPath(), "debtmanager_exports");
                if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);

                _jobManager.UpdateProgress(jobId, 10, "Đang xác định phạm vi thời gian...");
                var (rangeStart, rangeEndExclusive, periodLabel) = await PeriodResolver.ResolveAsync(
                    request.Period, request.ReportType, uow, ct);

                _jobManager.UpdateProgress(jobId, 20, "Đang phân bổ các mốc thời gian...");
                var buckets = BucketBuilder.Build(rangeStart, rangeEndExclusive, request.Granularity);

                if (buckets.Count > BucketBuilder.MaxBucketsAllowed)
                {
                    throw new InvalidOperationException($"Số mốc thời gian ({buckets.Count} cột) vượt quá giới hạn cho phép. Vui lòng chọn mốc lớn hơn (Tuần hoặc Tháng).");
                }

                _jobManager.UpdateProgress(jobId, 30, "Đang truy vấn dữ liệu từ máy chủ...");

                var sheets = new Dictionary<string, object>();
                var fileNamePrefix = GetFileNamePrefix(request.ReportType, request.DebtMode);
                var fileName = $"{fileNamePrefix}_{periodLabel}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
                var filePath = Path.Combine(tempDir, $"{jobId}.xlsx");

                switch (request.ReportType.ToLowerInvariant())
                {
                    case "purchases":
                        await SalesPurchaseReportBuilder.BuildPurchasesReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                        break;

                    case "inventory":
                        await InventoryInOutReportBuilder.BuildInventoryReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                        break;

                    case "inout":
                        await InventoryInOutReportBuilder.BuildInOutReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                        break;

                    case "cashflow":
                        await CashflowReportBuilder.BuildCashflowReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                        break;

                    case "debt":
                        await DebtReportBuilder.BuildDebtReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                        break;

                    case "sales":
                    case "employee_sales":
                    default:
                        await SalesPurchaseReportBuilder.BuildSalesReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                        break;
                }

                _jobManager.UpdateProgress(jobId, 85, "Đang ghi dữ liệu vào tệp Excel...");
                await MiniExcel.SaveAsAsync(filePath, sheets, overwriteFile: true);

                _jobManager.CompleteJob(jobId, filePath, fileName);
            }
            catch (Exception ex)
            {
                _jobManager.FailJob(jobId, ex.Message);
            }
        });

        return jobId;
    }

    public async Task<ExcelPreviewResultDto> GeneratePreviewAsync(
        ExportReportRequestDto request,
        IUnitOfWork uow,
        CancellationToken ct = default)
    {
        request.ProductIds ??= new();
        request.CustomerIds ??= new();
        request.SupplierIds ??= new();
        request.Warehouses ??= new();
        request.EmployeeIds ??= new();

        var reportTitle = GetReportTitle(request);
        var (rangeStart, rangeEndExclusive, periodLabel) = await PeriodResolver.ResolveAsync(
            request.Period, request.ReportType, uow, ct);

        var buckets = BucketBuilder.Build(rangeStart, rangeEndExclusive, request.Granularity);
        if (buckets.Count > BucketBuilder.MaxBucketsAllowed)
        {
            buckets = buckets.Take(BucketBuilder.MaxBucketsAllowed).ToList();
        }

        // Always generate detail sheet for preview
        var originalDetail = request.IncludeDetailSheet;
        request.IncludeDetailSheet = true;

        var sheets = new Dictionary<string, object>();
        var rType = request.ReportType.ToLowerInvariant();

        switch (rType)
        {
            case "purchases":
                await SalesPurchaseReportBuilder.BuildPurchasesReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                break;
            case "inventory":
                await InventoryInOutReportBuilder.BuildInventoryReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                break;
            case "inout":
                await InventoryInOutReportBuilder.BuildInOutReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                break;
            case "cashflow":
                await CashflowReportBuilder.BuildCashflowReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                break;
            case "debt":
                await DebtReportBuilder.BuildDebtReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                break;
            case "sales":
            case "employee_sales":
            default:
                await SalesPurchaseReportBuilder.BuildSalesReportAsync(sheets, request, buckets, rangeStart, rangeEndExclusive, uow, ct);
                break;
        }

        request.IncludeDetailSheet = originalDetail;

        var result = new ExcelPreviewResultDto
        {
            PeriodLabel = periodLabel,
            ReportTitle = char.ToUpper(reportTitle[0]) + reportTitle.Substring(1),
            Buckets = buckets.Select(b => b.Header).ToList()
        };

        List<string>? activeWarehouses = null;
        if (request.Warehouses != null && request.Warehouses.Count > 0)
        {
            activeWarehouses = request.Warehouses;
        }
        else if (request.BreakdownByWarehouse)
        {
            if (rType == "inventory" || rType == "debt")
            {
                activeWarehouses = new List<string> { "warehouse1", "warehouse2", "warehouse3" };
            }
            else if (rType == "purchases")
            {
                activeWarehouses = await uow.ImportVoucherItems.GetDistinctActiveWarehousesAsync(
                    rangeStart, rangeEndExclusive, request.SupplierIds, request.ProductIds, ct);
            }
            else
            {
                activeWarehouses = await uow.ExportVoucherItems.GetDistinctActiveWarehousesAsync(
                    rangeStart, rangeEndExclusive, request.CustomerIds, request.ProductIds, ct);
            }
        }

        SetupPreviewColumnMetadata(result, request, rType, activeWarehouses);

        if (sheets.Count > 0)
        {
            var firstPair = sheets.First();
            result.Sheet1Title = "Sheet 1: Tổng hợp";
            if (firstPair.Value is List<Dictionary<string, object>> summaryList)
            {
                result.TotalSummaryRows = summaryList.Count;
                if (summaryList.Count > 0)
                {
                    result.SummaryColumns = summaryList[0].Keys.ToList();

                    bool hasRealData = summaryList.Count > 1;
                    if (!hasRealData && summaryList.Count == 1)
                    {
                        var singleRow = summaryList[0];
                        hasRealData = singleRow.Values.Any(v => v is decimal d && d != 0 || v is int i && i != 0);
                    }
                    result.HasData = hasRealData;

                    if (summaryList.Count > 35)
                    {
                        var previewRows = summaryList.Take(34).ToList();
                        var lastTotal = summaryList.Last();
                        previewRows.Add(lastTotal);
                        result.SummaryRows = previewRows.Select(r => r.ToDictionary(k => k.Key, v => (object?)v.Value)).ToList();
                    }
                    else
                    {
                        result.SummaryRows = summaryList.Select(r => r.ToDictionary(k => k.Key, v => (object?)v.Value)).ToList();
                    }
                }
            }
        }

        if (sheets.TryGetValue("Chi_Tiet", out var detailObj) && detailObj is List<Dictionary<string, object>> detailList)
        {
            result.TotalDetailRows = detailList.Count;
            if (detailList.Count > 0)
            {
                result.DetailColumns = detailList[0].Keys.ToList();
                result.DetailRows = detailList.Take(35).Select(r => r.ToDictionary(k => k.Key, v => (object?)v.Value)).ToList();
            }
            else
            {
                result.DetailColumns = GetDefaultDetailColumns(rType);
                result.DetailRows = new();
            }
        }
        else if (request.IncludeDetailSheet)
        {
            result.TotalDetailRows = 0;
            result.DetailColumns = GetDefaultDetailColumns(rType);
            result.DetailRows = new();
        }

        return result;
    }

}
