using System.Globalization;
using AutoMapper;
using DebtManager.Application.DTOs.Reports;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;

namespace DebtManager.Application.Services;

public class ReportService : IReportService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IOwnerService _ownerService;

    public ReportService(IUnitOfWork uow, IMapper mapper, IOwnerService ownerService)
    {
        _uow = uow;
        _mapper = mapper;
        _ownerService = ownerService;
    }

    public async Task<StockReportResponseDto> GetStockReportAsync(string? month = null, CancellationToken ct = default)
    {
        var (start, end, periodLabel) = ResolvePeriod(month);

        var products = await _uow.Products.GetAllWithUnitsAsync(asNoTracking: true, ct);
        var importItems = await _uow.ImportVoucherItems.GetActiveWithVoucherInRangeAsync(start, end, ct);
        var exportItems = await _uow.ExportVoucherItems.GetActiveWithVoucherInRangeAsync(start, end, ct);
        var stockHistoriesAfterEnd = await _uow.StockHistories.GetByDateRangeAsync(end, null, ct);
        var stockHistoriesMonth = await _uow.StockHistories.GetByDateRangeAsync(start, end, ct);

        var response = new StockReportResponseDto
        {
            Month = periodLabel,
            FromDate = start,
            ToDate = end
        };

        foreach (var p in products)
        {
            var pHistAfter = stockHistoriesAfterEnd.Where(h => h.ProductId == p.Id).ToList();
            var pHistMonth = stockHistoriesMonth.Where(h => h.ProductId == p.Id).ToList();

            var netDeltaAfter = pHistAfter.Sum(h => h.Delta);
            var netDeltaMonth = pHistMonth.Sum(h => h.Delta);

            var closingStock = p.TotalStock - netDeltaAfter;
            var openingStock = closingStock - netDeltaMonth;

            var pImports = importItems.Where(i => i.ProductId == p.Id).ToList();
            var pExports = exportItems.Where(i => i.ProductId == p.Id).ToList();

            var inQty = pImports.Sum(i => i.BaseQuantity > 0 ? i.BaseQuantity : i.Quantity);
            var inAmount = pImports.Sum(i => i.LineTotal);
            var outQty = pExports.Sum(i => i.BaseQuantity > 0 ? i.BaseQuantity : i.Quantity);
            var outAmount = pExports.Sum(i => i.LineTotal);

            var allCurrentWhStocks = p.GetAllWarehouseStocks();

            StockReportWarehouseDetailDto BuildWarehouseDetail(string whId, decimal currentWhStock)
            {
                var whAfter = pHistAfter
                    .Where(h => string.Equals(h.Warehouse, whId, StringComparison.OrdinalIgnoreCase))
                    .Sum(h => h.Delta);
                var whMonth = pHistMonth
                    .Where(h => string.Equals(h.Warehouse, whId, StringComparison.OrdinalIgnoreCase))
                    .Sum(h => h.Delta);
                var whClosing = currentWhStock - whAfter;
                var whOpening = whClosing - whMonth;
                var whIn = pImports
                    .Where(i => string.Equals(i.ImportVoucher?.Warehouse, whId, StringComparison.OrdinalIgnoreCase))
                    .Sum(i => i.BaseQuantity > 0 ? i.BaseQuantity : i.Quantity);
                var whOut = pExports
                    .Where(e => string.Equals(e.ExportVoucher?.Warehouse, whId, StringComparison.OrdinalIgnoreCase))
                    .Sum(e => e.BaseQuantity > 0 ? e.BaseQuantity : e.Quantity);

                return new StockReportWarehouseDetailDto
                {
                    OpeningStock = whOpening,
                    ImportStock = whIn,
                    ExportStock = whOut,
                    ClosingStock = whClosing
                };
            }

            var wh1 = BuildWarehouseDetail("warehouse1", allCurrentWhStocks.GetValueOrDefault("warehouse1", p.StockWarehouse1));
            var wh2 = BuildWarehouseDetail("warehouse2", allCurrentWhStocks.GetValueOrDefault("warehouse2", p.StockWarehouse2));
            var wh3 = BuildWarehouseDetail("warehouse3", allCurrentWhStocks.GetValueOrDefault("warehouse3", p.StockWarehouse3));

            var warehouseStocksClosing = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in allCurrentWhStocks)
            {
                var whAfter = pHistAfter
                    .Where(h => string.Equals(h.Warehouse, kvp.Key, StringComparison.OrdinalIgnoreCase))
                    .Sum(h => h.Delta);
                warehouseStocksClosing[kvp.Key] = kvp.Value - whAfter;
            }

            var item = new StockReportItemDto
            {
                ProductId = p.Id,
                Sku = p.Sku,
                Name = p.Name,
                Category = p.Category,
                Uom = p.Uom ?? "Cái",
                UnitCost = p.UnitCost,
                WholesalePrice = p.WholesalePrice,
                RetailPrice = p.RetailPrice,
                OpeningStock = openingStock,
                OpeningValue = openingStock * p.UnitCost,
                ImportQty = inQty,
                ImportStock = inQty,
                ImportValue = inAmount,
                ExportQty = outQty,
                ExportStock = outQty,
                ExportValue = outAmount,
                ClosingStock = closingStock,
                ClosingValue = closingStock * p.UnitCost,
                Warehouse1 = wh1,
                Warehouse2 = wh2,
                Warehouse3 = wh3,
                WarehouseStocks = warehouseStocksClosing
            };

            response.Items.Add(item);
            response.TotalCostValue += item.TotalCostValue;
            response.TotalWholesaleValue += item.TotalWholesaleValue;
            response.TotalRetailValue += item.TotalRetailValue;
            response.TotalOpeningValue += item.OpeningValue;
            response.TotalImportValue += item.ImportValue;
            response.TotalExportValue += item.ExportValue;
            response.TotalClosingValue += item.ClosingValue;
        }

        return response;
    }

    public async Task<DebtReportResponseDto> GetDebtReportAsync(string? month = null, string? warehouse = null, CancellationToken ct = default)
    {
        var (start, end, periodLabel) = ResolvePeriod(month);

        var wh = (warehouse ?? "").Trim().ToLower();
        var isAllWh = string.IsNullOrEmpty(wh) || wh == "all" || wh == "overview";
        IReadOnlyCollection<string>? whFilter = isAllWh ? null : new[] { wh };

        var customers = await _uow.Customers.GetAllWithDebtsAsync(asNoTracking: true, ct: ct);
        var suppliers = await _uow.Suppliers.GetAllWithDebtsAsync(asNoTracking: true, ct: ct);

        var customerHistories = await _uow.CustomerDebtHistories.GetFromDateAsync(start, null, null, ct);
        var supplierHistories = await _uow.SupplierDebtHistories.GetFromDateAsync(start, null, null, ct);

        var response = new DebtReportResponseDto
        {
            Month = periodLabel,
            FromDate = start,
            ToDate = end,
            SelectedWarehouse = warehouse
        };

        foreach (var c in customers)
        {
            var cHistoriesAll = customerHistories.Where(h => h.CustomerId == c.Id).ToList();
            var cHistories = isAllWh
                ? cHistoriesAll
                : cHistoriesAll.Where(h => string.Equals(h.Warehouse, wh, StringComparison.OrdinalIgnoreCase)).ToList();

            var deltaAfter = cHistories.Where(h => h.CreatedAt >= end).Sum(h => h.Delta);
            var mHistories = cHistories.Where(h => h.CreatedAt >= start && h.CreatedAt < end).ToList();
            var deltaMonth = mHistories.Sum(h => h.Delta);

            decimal currentDebt = isAllWh
                ? c.Debt
                : (c.WarehouseDebts?.FirstOrDefault(w => w.Warehouse.ToLower() == wh)?.Debt ?? 0);

            var closingDebt = currentDebt - deltaAfter;
            var openingDebt = closingDebt - deltaMonth;

            var increase = mHistories.Where(h => h.Delta > 0).Sum(h => h.Delta);
            var decrease = mHistories.Where(h => h.Delta < 0).Sum(h => -h.Delta);

            decimal CalcCustWhDebt(string targetWh)
            {
                var currWh = c.WarehouseDebts?.FirstOrDefault(w => string.Equals(w.Warehouse, targetWh, StringComparison.OrdinalIgnoreCase))?.Debt ?? 0;
                var afterWh = cHistoriesAll.Where(h => h.CreatedAt >= end && string.Equals(h.Warehouse, targetWh, StringComparison.OrdinalIgnoreCase)).Sum(h => h.Delta);
                return currWh - afterWh;
            }

            var item = new DebtReportItemDto
            {
                PartnerId = c.Id,
                Code = c.Code,
                Name = c.Name,
                PartnerType = "customer",
                OpeningDebt = openingDebt,
                IncreaseDebt = increase,
                DecreaseDebt = decrease,
                ClosingDebt = closingDebt,
                DebtWarehouse1 = CalcCustWhDebt("warehouse1"),
                DebtWarehouse2 = CalcCustWhDebt("warehouse2"),
                DebtWarehouse3 = CalcCustWhDebt("warehouse3"),
            };
            response.Items.Add(item);

            if (openingDebt > 0) response.TotalOpeningReceivable += openingDebt;
            else response.TotalOpeningPayable += -openingDebt;

            if (closingDebt > 0) response.TotalClosingReceivable += closingDebt;
            else response.TotalClosingPayable += -closingDebt;
        }

        foreach (var s in suppliers)
        {
            var sHistoriesAll = supplierHistories.Where(h => h.SupplierId == s.Id).ToList();
            var sHistories = isAllWh
                ? sHistoriesAll
                : sHistoriesAll.Where(h => string.Equals(h.Warehouse, wh, StringComparison.OrdinalIgnoreCase)).ToList();

            var deltaAfter = sHistories.Where(h => h.CreatedAt >= end).Sum(h => h.Delta);
            var mHistories = sHistories.Where(h => h.CreatedAt >= start && h.CreatedAt < end).ToList();
            var deltaMonth = mHistories.Sum(h => h.Delta);

            decimal currentDebt = isAllWh
                ? s.Debt
                : (s.WarehouseDebts?.FirstOrDefault(w => w.Warehouse.ToLower() == wh)?.Debt ?? 0);

            var closingDebt = currentDebt - deltaAfter;
            var openingDebt = closingDebt - deltaMonth;

            var increase = mHistories.Where(h => h.Delta < 0).Sum(h => -h.Delta);
            var decrease = mHistories.Where(h => h.Delta > 0).Sum(h => h.Delta);

            decimal CalcSuppWhDebt(string targetWh)
            {
                var currWh = s.WarehouseDebts?.FirstOrDefault(w => string.Equals(w.Warehouse, targetWh, StringComparison.OrdinalIgnoreCase))?.Debt ?? 0;
                var afterWh = sHistoriesAll.Where(h => h.CreatedAt >= end && string.Equals(h.Warehouse, targetWh, StringComparison.OrdinalIgnoreCase)).Sum(h => h.Delta);
                return currWh - afterWh;
            }

            var item = new DebtReportItemDto
            {
                PartnerId = s.Id,
                Code = s.Code,
                Name = s.Name,
                PartnerType = "supplier",
                OpeningDebt = openingDebt,
                IncreaseDebt = increase,
                DecreaseDebt = decrease,
                ClosingDebt = closingDebt,
                DebtWarehouse1 = CalcSuppWhDebt("warehouse1"),
                DebtWarehouse2 = CalcSuppWhDebt("warehouse2"),
                DebtWarehouse3 = CalcSuppWhDebt("warehouse3"),
            };
            response.Items.Add(item);

            if (openingDebt > 0) response.TotalOpeningReceivable += openingDebt;
            else response.TotalOpeningPayable += -openingDebt;

            if (closingDebt > 0) response.TotalClosingReceivable += closingDebt;
            else response.TotalClosingPayable += -closingDebt;
        }

        return response;
    }

    public async Task<WarehouseSalesResponseDto> GetWarehouseSalesAsync(
        string? warehouse = null,
        string? month = null,
        string? type = null,
        string? sortBy = null,
        CancellationToken ct = default)
    {
        DateTime? startDate = null;
        DateTime? endDate = null;

        if (!string.IsNullOrWhiteSpace(month) && month != "ALL")
        {
            if (DateTime.TryParseExact(month.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            {
                startDate = new DateTime(parsedDate.Year, parsedDate.Month, parsedDate.Day, 0, 0, 0, DateTimeKind.Utc);
                endDate = startDate.Value.AddDays(1);
            }
            else if (DateTime.TryParseExact(month.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedMonth))
            {
                startDate = new DateTime(parsedMonth.Year, parsedMonth.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                endDate = startDate.Value.AddMonths(1);
            }
        }

        var wh = (warehouse ?? "").Trim().ToLower();
        var isAllWh = string.IsNullOrEmpty(wh) || wh == "all" || wh == "overview";

        var fromFilter = startDate?.AddDays(-1);
        var toFilter = endDate?.AddDays(1);

        var exports = await _uow.ExportVouchers.GetActiveWithItemsForSalesReportAsync(warehouse, fromFilter, toFilter, ct);
        var imports = await _uow.ImportVouchers.GetActiveWithItemsForSalesReportAsync(warehouse, fromFilter, toFilter, ct);

        var allProducts = await _uow.Products.GetAllWithUnitsAsync(asNoTracking: true, ct);
        var importItemsByProduct = imports
            .SelectMany(v => v.Items)
            .GroupBy(i => i.ProductId)
            .ToDictionary(g => g.Key, g => new { Qty = g.Sum(x => x.BaseQuantity > 0 ? x.BaseQuantity : x.Quantity), Amount = g.Sum(x => x.LineTotal) });

        var exportItemsByProduct = exports
            .SelectMany(v => v.Items)
            .GroupBy(i => i.ProductId)
            .ToDictionary(g => g.Key, g => new { Qty = g.Sum(x => x.BaseQuantity > 0 ? x.BaseQuantity : x.Quantity), Amount = g.Sum(x => x.LineTotal) });

        var productSales = allProducts.Select(p =>
        {
            var im = importItemsByProduct.GetValueOrDefault(p.Id);
            var ex = exportItemsByProduct.GetValueOrDefault(p.Id);
            decimal stock = isAllWh
                ? p.TotalStock
                : (wh == "warehouse1" ? p.StockWarehouse1
                   : wh == "warehouse2" ? p.StockWarehouse2
                   : wh == "warehouse3" ? p.StockWarehouse3
                   : p.GetAllWarehouseStocks().GetValueOrDefault(wh, 0));

            return new WarehouseProductSalesDto
            {
                ProductId = p.Id,
                Sku = p.Sku,
                Name = p.Name,
                Category = p.Category,
                Uom = p.Uom,
                UnitCost = p.UnitCost,
                WholesalePrice = p.WholesalePrice,
                RetailPrice = p.RetailPrice,
                ImportQty = im?.Qty ?? 0,
                ImportAmount = im?.Amount ?? 0,
                ExportQty = ex?.Qty ?? 0,
                ExportAmount = ex?.Amount ?? 0,
                CurrentStock = stock
            };
        }).Where(p => p.ImportQty > 0 || p.ExportQty > 0 || p.CurrentStock != 0).ToList();

        productSales = (sortBy?.ToLower()) switch
        {
            "export_amount_desc" => productSales.OrderByDescending(p => p.ExportAmount).ThenBy(p => p.Name).ToList(),
            "export_amount_asc" => productSales.OrderBy(p => p.ExportAmount).ThenBy(p => p.Name).ToList(),
            "import_amount_desc" => productSales.OrderByDescending(p => p.ImportAmount).ThenBy(p => p.Name).ToList(),
            "import_amount_asc" => productSales.OrderBy(p => p.ImportAmount).ThenBy(p => p.Name).ToList(),
            "export_qty_desc" => productSales.OrderByDescending(p => p.ExportQty).ThenBy(p => p.Name).ToList(),
            "export_qty_asc" => productSales.OrderBy(p => p.ExportQty).ThenBy(p => p.Name).ToList(),
            "import_qty_desc" => productSales.OrderByDescending(p => p.ImportQty).ThenBy(p => p.Name).ToList(),
            "import_qty_asc" => productSales.OrderBy(p => p.ImportQty).ThenBy(p => p.Name).ToList(),
            "name_asc" => productSales.OrderBy(p => p.Name).ToList(),
            "name_desc" => productSales.OrderByDescending(p => p.Name).ToList(),
            _ => productSales.OrderByDescending(p => p.ExportAmount).ThenByDescending(p => p.ImportAmount).ToList()
        };

        var allCustomers = await _uow.Customers.GetAllWithDebtsAsync(asNoTracking: true, ct: ct);
        var exportsByCustomer = exports
            .Where(v => v.CustomerId.HasValue)
            .GroupBy(v => v.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => new
            {
                Count = g.Count(),
                Amount = g.Sum(x => x.TotalSale),
                Qty = g.SelectMany(x => x.Items).Sum(i => i.BaseQuantity > 0 ? i.BaseQuantity : i.Quantity)
            });

        var customerSales = allCustomers.Select(c =>
        {
            var ex = exportsByCustomer.GetValueOrDefault(c.Id);
            return new WarehouseCustomerSalesDto
            {
                CustomerId = c.Id,
                Code = c.Code,
                Name = c.Name,
                Region = c.Region,
                Phone = c.PhonesJson,
                ExportCount = ex?.Count ?? 0,
                ExportAmount = ex?.Amount ?? 0,
                ExportQty = ex?.Qty ?? 0,
                ImportQty = 0,
                ImportAmount = 0
            };
        }).Where(c => c.ExportCount > 0).ToList();

        customerSales = (sortBy?.ToLower()) switch
        {
            "export_amount_desc" => customerSales.OrderByDescending(c => c.ExportAmount).ToList(),
            "export_amount_asc" => customerSales.OrderBy(c => c.ExportAmount).ToList(),
            "export_qty_desc" => customerSales.OrderByDescending(c => c.ExportQty).ToList(),
            "export_qty_asc" => customerSales.OrderBy(c => c.ExportQty).ToList(),
            "count_desc" => customerSales.OrderByDescending(c => c.ExportCount).ToList(),
            "name_asc" => customerSales.OrderBy(c => c.Name).ToList(),
            _ => customerSales.OrderByDescending(c => c.ExportAmount).ToList()
        };

        var allSuppliers = await _uow.Suppliers.GetAllWithDebtsAsync(asNoTracking: true, ct: ct);
        var importsBySupplier = imports
            .Where(v => v.SupplierId.HasValue)
            .GroupBy(v => v.SupplierId!.Value)
            .ToDictionary(g => g.Key, g => new
            {
                Count = g.Count(),
                Amount = g.Sum(x => x.TotalAmount),
                Qty = g.SelectMany(x => x.Items).Sum(i => i.BaseQuantity > 0 ? i.BaseQuantity : i.Quantity)
            });

        var supplierSales = allSuppliers.Select(s =>
        {
            var im = importsBySupplier.GetValueOrDefault(s.Id);
            return new WarehouseSupplierSalesDto
            {
                SupplierId = s.Id,
                Code = s.Code,
                Name = s.Name,
                Region = s.Region,
                Phone = s.PhonesJson,
                ImportCount = im?.Count ?? 0,
                ImportAmount = im?.Amount ?? 0,
                ImportQty = im?.Qty ?? 0,
                ExportQty = 0,
                ExportAmount = 0
            };
        }).Where(s => s.ImportCount > 0).ToList();

        supplierSales = (sortBy?.ToLower()) switch
        {
            "import_amount_desc" => supplierSales.OrderByDescending(s => s.ImportAmount).ToList(),
            "import_amount_asc" => supplierSales.OrderBy(s => s.ImportAmount).ToList(),
            "import_qty_desc" => supplierSales.OrderByDescending(s => s.ImportQty).ToList(),
            "import_qty_asc" => supplierSales.OrderBy(s => s.ImportQty).ToList(),
            "count_desc" => supplierSales.OrderByDescending(s => s.ImportCount).ToList(),
            "name_asc" => supplierSales.OrderBy(s => s.Name).ToList(),
            _ => supplierSales.OrderByDescending(s => s.ImportAmount).ToList()
        };

        return new WarehouseSalesResponseDto
        {
            Warehouse = isAllWh ? "Tất cả kho" : wh,
            Period = month ?? "Tất cả",
            TotalImportAmount = imports.Sum(v => v.TotalAmount),
            TotalExportAmount = exports.Sum(v => v.TotalSale),
            TotalImportQty = imports.SelectMany(v => v.Items).Sum(i => i.BaseQuantity > 0 ? i.BaseQuantity : i.Quantity),
            TotalExportQty = exports.SelectMany(v => v.Items).Sum(i => i.BaseQuantity > 0 ? i.BaseQuantity : i.Quantity),
            ProductSales = productSales,
            CustomerSales = customerSales,
            SupplierSales = supplierSales
        };
    }

    public async Task<DashboardResponseDto> GetDashboardSummaryAsync(string? month = null, CancellationToken ct = default)
    {
        var (start, end, _) = ResolveMonthPeriod(month);

        var products = await _uow.Products.GetAllWithUnitsAsync(asNoTracking: true, ct);
        var customers = await _uow.Customers.GetAllWithDebtsAsync(asNoTracking: true, ct: ct);
        var suppliers = await _uow.Suppliers.GetAllWithDebtsAsync(asNoTracking: true, ct: ct);
        var warehouses = await _ownerService.GetWarehousesAsync(ct);

        var totalReceivedMonth = await _uow.Receipts.SumInRangeAsync(start, end, ct);
        var totalPaidMonth = await _uow.Payments.SumActiveInRangeAsync(start, end, ct);
        var recentExports = await _uow.ExportVouchers.GetRecentInMonthAsync(start, end, 6, ct);
        var recentImports = await _uow.ImportVouchers.GetRecentInMonthAsync(start, end, 6, ct);

        var totalAllStock = products.Sum(p => p.TotalStock);
        var totalStockValue = products.Sum(p => p.TotalStock * p.UnitCost);
        var totalReceivables = customers.Where(c => c.Debt > 0).Sum(c => c.Debt);
        var debtCustomerCount = customers.Count(c => c.Debt > 0);
        var totalPayables = suppliers.Where(s => s.Debt < 0).Sum(s => Math.Abs(s.Debt));
        var debtSupplierCount = suppliers.Count(s => s.Debt < 0);

        var lowStockEntities = products
            .Where(p => p.ReorderPoint > 0 && p.TotalStock <= p.ReorderPoint)
            .OrderBy(p => p.TotalStock)
            .ThenBy(p => p.Name)
            .ToList();

        var warehouseStats = warehouses.Select(wh =>
        {
            decimal stock = 0;
            int count = 0;
            foreach (var p in products)
            {
                var whStock = p.GetWarehouseStock(wh.Id);
                if (whStock > 0)
                {
                    stock += whStock;
                    count++;
                }
            }

            var percent = totalAllStock > 0
                ? (int)Math.Round(stock / totalAllStock * 100m, MidpointRounding.AwayFromZero)
                : 0;

            return new DashboardWarehouseStatDto
            {
                Id = wh.Id,
                Name = wh.Name,
                ShortName = wh.ShortName,
                Color = wh.Color,
                Address = wh.Address,
                Note = wh.Note,
                Stock = stock,
                ProductCount = count,
                Percent = percent
            };
        }).ToList();

        var warehouseNameMap = warehouses.ToDictionary(
            w => w.Id,
            w => !string.IsNullOrWhiteSpace(w.ShortName) ? w.ShortName : w.Name,
            StringComparer.OrdinalIgnoreCase);

        string ResolveWhName(string? whId) =>
            !string.IsNullOrWhiteSpace(whId) && warehouseNameMap.TryGetValue(whId, out var label)
                ? label
                : (string.IsNullOrWhiteSpace(whId) ? "Kho" : whId);

        var recentActivities = recentExports.Select(e =>
        {
            var isSupplier = e.PartnerType == "supplier" || (!e.CustomerId.HasValue && e.SupplierId.HasValue);
            var partnerName = isSupplier
                ? (e.Supplier?.Name ?? "Nhà cung cấp")
                : (e.Customer?.Name ?? "Khách hàng");
            return new DashboardActivityDto
            {
                Id = $"exp-{e.Id}",
                Type = "export",
                Title = $"Xuất bán #{e.VoucherNumber}",
                Subtitle = $"{partnerName} • {ResolveWhName(e.Warehouse)}",
                Amount = e.TotalSale,
                Date = e.Date,
                Status = e.Status
            };
        }).Concat(recentImports.Select(i =>
        {
            var isCustomer = i.PartnerType == "customer" || (!i.SupplierId.HasValue && i.CustomerId.HasValue);
            var partnerName = isCustomer
                ? (i.Customer?.Name ?? "Khách hàng")
                : (i.Supplier?.Name ?? "Nhà cung cấp");
            return new DashboardActivityDto
            {
                Id = $"imp-{i.Id}",
                Type = "import",
                Title = $"Nhập kho #{i.VoucherNumber}",
                Subtitle = $"{partnerName} • {ResolveWhName(i.Warehouse)}",
                Amount = i.TotalAmount,
                Date = i.Date,
                Status = i.Status
            };
        }))
        .OrderByDescending(a => a.Date)
        .Take(6)
        .ToList();

        return new DashboardResponseDto
        {
            Metrics = new DashboardMetricsDto
            {
                TotalAllStock = totalAllStock,
                TotalStockValue = totalStockValue,
                TotalReceivables = totalReceivables,
                TotalPayables = totalPayables,
                TotalReceivedMonth = totalReceivedMonth,
                TotalPaidMonth = totalPaidMonth,
                NetCashflow = totalReceivedMonth - totalPaidMonth,
                ProductCount = products.Count,
                CustomerCount = customers.Count,
                SupplierCount = suppliers.Count,
                DebtCustomerCount = debtCustomerCount,
                DebtSupplierCount = debtSupplierCount
            },
            WarehouseStats = warehouseStats,
            LowStockProducts = _mapper.Map<List<DashboardLowStockProductDto>>(lowStockEntities),
            RecentExports = _mapper.Map<List<DashboardRecentExportDto>>(recentExports.Take(5).ToList()),
            RecentImports = _mapper.Map<List<DashboardRecentImportDto>>(recentImports.Take(5).ToList()),
            RecentActivities = recentActivities
        };
    }

    private static (DateTime Start, DateTime End, string PeriodLabel) ResolvePeriod(string? month)
    {
        if (!string.IsNullOrWhiteSpace(month) && DateTime.TryParseExact(month.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            var start = new DateTime(parsedDate.Year, parsedDate.Month, parsedDate.Day, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.AddDays(1), $"{start.Year:D4}-{start.Month:D2}-{start.Day:D2}");
        }

        if (!string.IsNullOrWhiteSpace(month) && DateTime.TryParseExact(month.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedMonth))
        {
            var start = new DateTime(parsedMonth.Year, parsedMonth.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.AddMonths(1), $"{start.Year:D4}-{start.Month:D2}");
        }

        var now = DateTime.UtcNow;
        var cur = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        return (cur, cur.AddMonths(1), $"{cur.Year:D4}-{cur.Month:D2}");
    }

    private static (DateTime Start, DateTime End, string PeriodLabel) ResolveMonthPeriod(string? month)
    {
        if (!string.IsNullOrWhiteSpace(month) && DateTime.TryParseExact(month.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedMonth))
        {
            var start = new DateTime(parsedMonth.Year, parsedMonth.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.AddMonths(1), $"{start.Year:D4}-{start.Month:D2}");
        }

        var now = DateTime.UtcNow;
        var cur = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        return (cur, cur.AddMonths(1), $"{cur.Year:D4}-{cur.Month:D2}");
    }
}
