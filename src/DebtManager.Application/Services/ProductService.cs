using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Common;
using DebtManager.Application.DTOs.Products;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class ProductService : IProductService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public ProductService(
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

    public async Task<List<ProductDto>> GetProductsAsync(string? search = null, int? supplierId = null, CancellationToken ct = default)
    {
        var products = await _uow.Products.GetListAsync(search, supplierId, ct);
        return _mapper.Map<List<ProductDto>>(products);
    }

    public async Task<ProductPagedResult> GetPagedProductsAsync(
        string? search = null,
        int? supplierId = null,
        string? warehouse = null,
        string? sortBy = null,
        int page = 1,
        int pageSize = 15,
        string? category = null,
        string? fromDate = null,
        string? toDate = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = pageSize > 0 ? pageSize : 15;

        var paged = await _uow.Products.GetPagedAsync(search, supplierId, warehouse, sortBy, page, pageSize, category, ct);
        var productIds = paged.Items.Select(p => p.Id).ToList();

        var (startDate, endDate) = PriorityMetrics.ParseDateRange(fromDate, toDate);
        var importItemBreakdown = await _uow.ImportVoucherItems.GetWarehouseBreakdownByProductsAsync(productIds, startDate, endDate, ct);
        var exportItemBreakdown = await _uow.ExportVoucherItems.GetWarehouseBreakdownByProductsAsync(productIds, startDate, endDate, ct);

        var dtos = paged.Items.Select(p =>
        {
            var dto = _mapper.Map<ProductDto>(p);
            var pImports = importItemBreakdown.Where(x => x.ProductId == p.Id).ToList();
            var pExports = exportItemBreakdown.Where(x => x.ProductId == p.Id).ToList();

            var allWhs = pImports.Select(x => x.Warehouse).Union(pExports.Select(x => x.Warehouse)).Distinct();
            foreach (var w in allWhs)
            {
                var im = pImports.FirstOrDefault(x => x.Warehouse == w);
                var ex = pExports.FirstOrDefault(x => x.Warehouse == w);
                dto.WarehouseMetrics[w] = new ProductWarehouseMetricDto
                {
                    ImportQty = im?.Qty ?? 0,
                    ImportAmount = im?.Amount ?? 0,
                    ExportQty = ex?.Qty ?? 0,
                    ExportAmount = ex?.Amount ?? 0,
                    ReceiptAmount = ex?.Amount ?? 0,
                    PaymentAmount = im?.Amount ?? 0
                };
            }

            dto.TotalImportQty = pImports.Sum(x => x.Qty);
            dto.TotalImportAmount = pImports.Sum(x => x.Amount);
            dto.TotalExportQty = pExports.Sum(x => x.Qty);
            dto.TotalExportAmount = pExports.Sum(x => x.Amount);
            dto.TotalReceiptAmount = dto.TotalExportAmount;
            dto.TotalPaymentAmount = dto.TotalImportAmount;
            return dto;
        }).ToList();

        return new ProductPagedResult
        {
            Items = dtos,
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize,
            TotalStockQty = paged.TotalStockQty,
            TotalCostVal = paged.TotalCostVal,
            TotalWholesaleVal = paged.TotalWholesaleVal,
            TotalRetailVal = paged.TotalRetailVal,
            TotalImportQty = dtos.Sum(d => d.TotalImportQty),
            TotalImportAmount = dtos.Sum(d => d.TotalImportAmount),
            TotalExportQty = dtos.Sum(d => d.TotalExportQty),
            TotalExportAmount = dtos.Sum(d => d.TotalExportAmount),
            TotalReceiptAmount = dtos.Sum(d => d.TotalReceiptAmount),
            TotalPaymentAmount = dtos.Sum(d => d.TotalPaymentAmount),
            CategoryCounts = paged.CategoryCounts,
            SupplierCounts = paged.SupplierCounts
        };
    }

    public async Task<ProductDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var product = await _uow.Products.GetByIdWithDetailsAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy sản phẩm với ID {id}");

        return _mapper.Map<ProductDto>(product);
    }

    public async Task<ProductDto> CreateProductAsync(CreateProductDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Tên sản phẩm không được để trống");
        }

        if (dto.SupplierId.HasValue)
        {
            var supplierExists = await _uow.Suppliers.ExistsAsync(dto.SupplierId.Value, ct);
            if (!supplierExists)
            {
                throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {dto.SupplierId.Value}");
            }
        }

        var sku = string.IsNullOrWhiteSpace(dto.Sku)
            ? $"SP{(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 1000000):D6}"
            : dto.Sku.Trim();

        var totalStock = dto.StockWarehouse1 + dto.StockWarehouse2 + dto.StockWarehouse3;

        var product = new Product
        {
            Sku = sku,
            Name = dto.Name.Trim(),
            Category = dto.Category?.Trim(),
            Uom = dto.Uom?.Trim(),
            Barcode = dto.Barcode?.Trim(),
            SupplierId = dto.SupplierId,
            UnitCost = dto.UnitCost,
            WholesalePrice = dto.WholesalePrice,
            RetailPrice = dto.RetailPrice,
            StockWarehouse1 = dto.StockWarehouse1,
            StockWarehouse2 = dto.StockWarehouse2,
            StockWarehouse3 = dto.StockWarehouse3,
            TotalStock = totalStock,
            ReorderPoint = dto.ReorderPoint,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        if (dto.WarehouseStocks != null)
        {
            foreach (var kvp in dto.WarehouseStocks)
            {
                product.SetWarehouseStock(kvp.Key, kvp.Value);
            }
        }

        await _uow.Products.AddAsync(product, ct);
        await _uow.SaveChangesAsync(ct);

        var baseUomName = !string.IsNullOrWhiteSpace(product.Uom) ? product.Uom.Trim() : "Cái";
        if (dto.Units != null && dto.Units.Count > 0)
        {
            var validUnits = dto.Units
                .Where(u => !string.IsNullOrWhiteSpace(u.UnitName))
                .GroupBy(u => u.UnitName.Trim().ToLowerInvariant())
                .Select(g => g.First())
                .OrderBy(u => u.ConversionRate > 0 ? u.ConversionRate : 1m)
                .ToList();

            if (validUnits.Count > 0)
            {
                var minRate = validUnits[0].ConversionRate > 0 ? validUnits[0].ConversionRate : 1m;
                for (int idx = 0; idx < validUnits.Count; idx++)
                {
                    var u = validUnits[idx];
                    var unitName = u.UnitName.Trim();
                    var isBase = idx == 0;
                    var normalizedRate = isBase ? 1m : Math.Round((u.ConversionRate > 0 ? u.ConversionRate : 1m) / minRate, 4);

                    var pUnit = new ProductUnit
                    {
                        ProductId = product.Id,
                        UnitName = unitName,
                        ConversionRate = normalizedRate,
                        IsBaseUnit = isBase,
                        Barcode = u.Barcode?.Trim(),
                        RetailPrice = u.RetailPrice > 0 ? u.RetailPrice : (normalizedRate * product.RetailPrice),
                        WholesalePrice = u.WholesalePrice > 0 ? u.WholesalePrice : (normalizedRate * product.WholesalePrice),
                        CanSell = u.CanSell
                    };
                    await _uow.ProductUnits.AddAsync(pUnit, ct);
                }

                if (!validUnits.Any(u => u.UnitName.Trim().Equals(baseUomName, StringComparison.OrdinalIgnoreCase)))
                {
                    product.Uom = validUnits[0].UnitName.Trim();
                    _uow.Products.Update(product);
                }
            }
        }
        else
        {
            var pUnit = new ProductUnit
            {
                ProductId = product.Id,
                UnitName = baseUomName,
                ConversionRate = 1,
                IsBaseUnit = true,
                RetailPrice = product.RetailPrice,
                WholesalePrice = product.WholesalePrice,
                CanSell = true
            };
            await _uow.ProductUnits.AddAsync(pUnit, ct);
        }
        await _uow.SaveChangesAsync(ct);

        var allStocks = product.GetAllWarehouseStocks();
        bool hasInitialStock = false;
        foreach (var kvp in allStocks)
        {
            if (kvp.Value != 0)
            {
                await RecordInitialStockAsync(product.Id, kvp.Key, kvp.Value, ct);
                hasInitialStock = true;
            }
        }

        if (hasInitialStock)
        {
            await _uow.SaveChangesAsync(ct);
        }

        var result = await GetByIdAsync(product.Id, ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "CREATE",
            "Product",
            result.Sku,
            result.Name,
            $"Thêm sản phẩm mới: {result.Name} (SKU: {result.Sku})",
            ct);

        return result;
    }

    public async Task<ProductDto> UpdateProductAsync(int id, UpdateProductDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Tên sản phẩm không được để trống");
        }

        var product = await _uow.Products.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy sản phẩm với ID {id}");

        if (dto.SupplierId.HasValue)
        {
            var supplierExists = await _uow.Suppliers.ExistsAsync(dto.SupplierId.Value, ct);
            if (!supplierExists)
            {
                throw new NotFoundException($"Không tìm thấy nhà cung cấp với ID {dto.SupplierId.Value}");
            }
        }

        var oldSku = product.Sku;
        var oldName = product.Name;

        if (!string.IsNullOrWhiteSpace(dto.Sku))
        {
            var newSku = dto.Sku.Trim();
            if (!string.Equals(product.Sku, newSku, StringComparison.OrdinalIgnoreCase))
            {
                var skuExists = await _uow.Products.SkuExistsAsync(newSku, id, ct);
                if (skuExists)
                {
                    throw new ValidationException($"Mã SKU '{newSku}' đã tồn tại trong hệ thống");
                }
            }
            product.Sku = newSku;
        }

        product.Name = dto.Name.Trim();
        product.Category = dto.Category?.Trim();
        product.Uom = dto.Uom?.Trim();
        product.Barcode = dto.Barcode?.Trim();
        product.SupplierId = dto.SupplierId;
        product.UnitCost = dto.UnitCost;
        product.WholesalePrice = dto.WholesalePrice;
        product.RetailPrice = dto.RetailPrice;
        product.ReorderPoint = dto.ReorderPoint;
        product.UpdatedAt = DateTime.UtcNow;

        _uow.Products.Update(product);

        if (product.Sku != oldSku || product.Name != oldName)
        {
            var importItems = await _uow.ImportVoucherItems.GetByProductIdAsync(id, ct);
            foreach (var item in importItems)
            {
                item.Sku = product.Sku;
                item.ProductName = product.Name;
                _uow.ImportVoucherItems.Update(item);
            }
        }

        if (dto.Units != null)
        {
            var existingUnits = await _uow.ProductUnits.GetByProductIdAsync(id, ct);

            var validUnits = dto.Units
                .Where(u => !string.IsNullOrWhiteSpace(u.UnitName))
                .GroupBy(u => u.UnitName.Trim().ToLowerInvariant())
                .Select(g => g.First())
                .OrderBy(u => u.ConversionRate > 0 ? u.ConversionRate : 1m)
                .ToList();

            var keptNames = validUnits.Select(u => u.UnitName.Trim().ToLowerInvariant()).ToHashSet();
            var usedExistingIds = new HashSet<int>();

            if (validUnits.Count > 0)
            {
                var minRate = validUnits[0].ConversionRate > 0 ? validUnits[0].ConversionRate : 1m;
                for (int idx = 0; idx < validUnits.Count; idx++)
                {
                    var u = validUnits[idx];
                    var unitName = u.UnitName.Trim();
                    var isBase = idx == 0;
                    var normalizedRate = isBase ? 1m : Math.Round((u.ConversionRate > 0 ? u.ConversionRate : 1m) / minRate, 4);

                    var existing = existingUnits.FirstOrDefault(x =>
                        !usedExistingIds.Contains(x.Id) &&
                        x.UnitName.Equals(unitName, StringComparison.OrdinalIgnoreCase));

                    if (existing == null && u.Id.HasValue && u.Id.Value > 0)
                    {
                        existing = existingUnits.FirstOrDefault(x =>
                            x.Id == u.Id.Value &&
                            !usedExistingIds.Contains(x.Id) &&
                            !keptNames.Contains(x.UnitName.ToLowerInvariant()));
                    }

                    if (existing != null)
                    {
                        usedExistingIds.Add(existing.Id);
                        existing.UnitName = unitName;
                        existing.ConversionRate = normalizedRate;
                        existing.IsBaseUnit = isBase;
                        existing.Barcode = u.Barcode?.Trim();
                        existing.RetailPrice = u.RetailPrice;
                        existing.WholesalePrice = u.WholesalePrice;
                        existing.CanSell = u.CanSell;
                        _uow.ProductUnits.Update(existing);
                    }
                    else
                    {
                        var newUnit = new ProductUnit
                        {
                            ProductId = id,
                            UnitName = unitName,
                            ConversionRate = normalizedRate,
                            IsBaseUnit = isBase,
                            Barcode = u.Barcode?.Trim(),
                            RetailPrice = u.RetailPrice,
                            WholesalePrice = u.WholesalePrice,
                            CanSell = u.CanSell
                        };
                        await _uow.ProductUnits.AddAsync(newUnit, ct);
                    }
                }

                var currentUom = product.Uom?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(currentUom) ||
                    !validUnits.Any(u => u.UnitName.Trim().Equals(currentUom, StringComparison.OrdinalIgnoreCase)))
                {
                    product.Uom = validUnits[0].UnitName.Trim();
                    _uow.Products.Update(product);
                }
            }

            var toRemove = existingUnits.Where(u => !usedExistingIds.Contains(u.Id) && !keptNames.Contains(u.UnitName.ToLowerInvariant())).ToList();
            if (toRemove.Count > 0)
            {
                _uow.ProductUnits.RemoveRange(toRemove);
            }
        }

        await _uow.SaveChangesAsync(ct);

        var result = await GetByIdAsync(product.Id, ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "UPDATE",
            "Product",
            result.Sku,
            result.Name,
            $"Cập nhật thông tin sản phẩm: {result.Name} (SKU: {result.Sku})",
            ct);

        return result;
    }

    public async Task<bool> AdjustStockAsync(int id, StockAdjustDto dto, CancellationToken ct = default)
    {
        var product = await _uow.Products.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy sản phẩm với ID {id}");

        var warehouse = string.IsNullOrWhiteSpace(dto.Warehouse) ? DomainConstants.Warehouses.Warehouse1 : dto.Warehouse;
        decimal beforeWhStock = product.GetWarehouseStock(warehouse);

        decimal delta = dto.Quantity.HasValue
            ? dto.Quantity.Value - beforeWhStock
            : dto.Delta.GetValueOrDefault();

        var afterWhStock = beforeWhStock + delta;
        var beforeTotal = product.TotalStock;

        product.SetWarehouseStock(warehouse, afterWhStock);
        var afterTotal = product.TotalStock;
        product.UpdatedAt = DateTime.UtcNow;

        var history = new StockHistory
        {
            ProductId = product.Id,
            Warehouse = warehouse,
            SourceType = DomainConstants.SourceTypes.ManualAdjustment,
            Reason = dto.Reason ?? "Điều chỉnh kho thủ công",
            Note = dto.Note,
            BeforeWarehouseStock = beforeWhStock,
            Delta = delta,
            AfterWarehouseStock = afterWhStock,
            BeforeTotalStock = beforeTotal,
            AfterTotalStock = afterTotal,
            ChangeDate = dto.ChangeDate ?? DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };

        _uow.Products.Update(product);
        await _uow.StockHistories.AddAsync(history, ct);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "ADJUST_STOCK",
            "Product",
            product.Sku,
            product.Name,
            $"Điều chỉnh tồn kho ({warehouse}): Lượng đổi {(delta > 0 ? "+" : "")}{delta:N0}. Lý do: {history.Reason}",
            ct);

        return true;
    }

    public async Task<List<StockHistoryDto>> GetStockHistoryAsync(int productId, string? month = null, string? fromDate = null, string? toDate = null, CancellationToken ct = default)
    {
        var productExists = await _uow.Products.ExistsAsync(productId, ct);
        if (!productExists)
        {
            throw new NotFoundException($"Không tìm thấy sản phẩm với ID {productId}");
        }

        var list = await _uow.StockHistories.GetByProductIdAsync(productId, month, fromDate, toDate, ct);
        return _mapper.Map<List<StockHistoryDto>>(list);
    }

    private async Task RecordInitialStockAsync(int productId, string warehouse, decimal qty, CancellationToken ct)
    {
        var history = new StockHistory
        {
            ProductId = productId,
            Warehouse = warehouse,
            SourceType = "init",
            Reason = "Tồn kho ban đầu",
            BeforeWarehouseStock = 0,
            Delta = qty,
            AfterWarehouseStock = qty,
            BeforeTotalStock = 0,
            AfterTotalStock = qty,
            ChangeDate = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        await _uow.StockHistories.AddAsync(history, ct);
    }

    public Task<List<string>> GetCategoriesAsync(CancellationToken ct = default)
        => _uow.Products.GetDistinctCategoriesAsync(ct);

    public Task<EntityLedgerResponseDto> GetLedgerAsync(int productId, string? warehouse = null, string? month = null, string? fromDate = null, string? toDate = null, CancellationToken ct = default) =>
        Ledgers.EntityLedgerService.GetProductLedgerAsync(_uow, productId, warehouse, month, fromDate, toDate, ct);
}
