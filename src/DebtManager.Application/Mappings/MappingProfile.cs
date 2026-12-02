using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.DTOs.Audit;
using DebtManager.Application.DTOs.Customers;
using DebtManager.Application.DTOs.Employees;
using DebtManager.Application.DTOs.ExportVouchers;
using DebtManager.Application.DTOs.ImportVouchers;
using DebtManager.Application.DTOs.Owners;
using DebtManager.Application.DTOs.Payments;
using DebtManager.Application.DTOs.Products;
using DebtManager.Application.DTOs.Receipts;
using DebtManager.Application.DTOs.Reports;
using DebtManager.Application.DTOs.Suppliers;
using DebtManager.Application.DTOs.Users;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Mappings;

public sealed record EmployeeWithStatsSource(Employee Employee, int ExportCount, decimal TotalExportValue);

public class MappingProfile : Profile
{
    public MappingProfile()
    {
        CreateMap<ProductUnit, ProductUnitDto>();

        CreateMap<Product, ProductDto>()
            .ForMember(d => d.SupplierName, o => o.MapFrom(s => s.Supplier != null ? s.Supplier.Name : null))
            .ForMember(d => d.WarehouseStocks, o => o.MapFrom(s => s.GetAllWarehouseStocks()))
            .ForMember(d => d.FormattedStock, o => o.MapFrom(s => ProductFormattingHelper.FormatStockDisplay(s.TotalStock, s.Units, s.Uom)))
            .ForMember(d => d.Units, o => o.MapFrom(s => MapProductUnits(s)))
            .ForMember(d => d.TotalImportQty, o => o.Ignore())
            .ForMember(d => d.TotalExportQty, o => o.Ignore())
            .ForMember(d => d.TotalImportAmount, o => o.Ignore())
            .ForMember(d => d.TotalExportAmount, o => o.Ignore())
            .ForMember(d => d.TotalReceiptAmount, o => o.Ignore())
            .ForMember(d => d.TotalPaymentAmount, o => o.Ignore())
            .ForMember(d => d.WarehouseMetrics, o => o.Ignore());

        CreateMap<StockHistory, StockHistoryDto>();

        CreateMap<Customer, CustomerDto>()
            .ForMember(d => d.WarehouseDebts, o => o.MapFrom(s => MapCustomerWarehouseDebts(s)))
            .ForMember(d => d.TotalExportAmount, o => o.Ignore())
            .ForMember(d => d.TotalReceiptAmount, o => o.Ignore())
            .ForMember(d => d.TotalImportAmount, o => o.Ignore())
            .ForMember(d => d.TotalPaymentAmount, o => o.Ignore())
            .ForMember(d => d.WarehouseExports, o => o.Ignore())
            .ForMember(d => d.WarehouseImports, o => o.Ignore());

        CreateMap<CustomerDebtHistory, CustomerDebtHistoryDto>();

        CreateMap<Supplier, SupplierDto>()
            .ForMember(d => d.WarehouseDebts, o => o.MapFrom(s => MapSupplierWarehouseDebts(s)))
            .ForMember(d => d.TotalImportAmount, o => o.Ignore())
            .ForMember(d => d.TotalPaymentAmount, o => o.Ignore())
            .ForMember(d => d.TotalExportAmount, o => o.Ignore())
            .ForMember(d => d.TotalReceiptAmount, o => o.Ignore())
            .ForMember(d => d.WarehouseImports, o => o.Ignore())
            .ForMember(d => d.WarehouseExports, o => o.Ignore());

        CreateMap<SupplierDebtHistory, SupplierDebtHistoryDto>();

        CreateMap<Employee, EmployeeDto>()
            .ForMember(d => d.ExportCount, o => o.Ignore())
            .ForMember(d => d.TotalExportValue, o => o.Ignore());

        CreateMap<EmployeeWithStatsSource, EmployeeDto>()
            .ForMember(d => d.Id, o => o.MapFrom(s => s.Employee.Id))
            .ForMember(d => d.Name, o => o.MapFrom(s => s.Employee.Name))
            .ForMember(d => d.Phone, o => o.MapFrom(s => s.Employee.Phone))
            .ForMember(d => d.Notes, o => o.MapFrom(s => s.Employee.Notes))
            .ForMember(d => d.CreatedAt, o => o.MapFrom(s => s.Employee.CreatedAt))
            .ForMember(d => d.ExportCount, o => o.MapFrom(s => s.ExportCount))
            .ForMember(d => d.TotalExportValue, o => o.MapFrom(s => s.TotalExportValue));

        CreateMap<ExportVoucherItem, ExportVoucherItemDto>()
            .ForMember(d => d.ProductName, o => o.MapFrom(s => s.Product != null ? s.Product.Name : string.Empty))
            .ForMember(d => d.Sku, o => o.MapFrom(s => s.Product != null ? s.Product.Sku : string.Empty))
            .ForMember(d => d.Uom, o => o.MapFrom(s => s.Product != null ? (s.Product.Uom ?? string.Empty) : string.Empty));

        CreateMap<ExportVoucher, ExportVoucherDto>()
            .ForMember(d => d.PartnerType, o => o.MapFrom(s => ResolveExportPartnerType(s)))
            .ForMember(d => d.CustomerName, o => o.MapFrom(s => s.Customer != null ? s.Customer.Name : string.Empty))
            .ForMember(d => d.CustomerDebt, o => o.MapFrom(s => s.Customer != null ? s.Customer.Debt : 0m))
            .ForMember(d => d.SupplierName, o => o.MapFrom(s => s.Supplier != null ? s.Supplier.Name : string.Empty))
            .ForMember(d => d.PartnerName, o => o.MapFrom(s => ResolveExportPartnerName(s)))
            .ForMember(d => d.PartnerDebt, o => o.MapFrom(s => ResolveExportPartnerDebt(s)))
            .ForMember(d => d.EmployeeName, o => o.MapFrom(s => s.Employee != null ? s.Employee.Name : s.EmployeeName));

        CreateMap<ImportVoucherItem, ImportVoucherItemDto>()
            .ForMember(d => d.Uom, o => o.MapFrom(s => s.Product != null ? (s.Product.Uom ?? string.Empty) : string.Empty));

        CreateMap<ImportVoucher, ImportVoucherDto>()
            .ForMember(d => d.PartnerType, o => o.MapFrom(s => ResolveImportPartnerType(s)))
            .ForMember(d => d.SupplierName, o => o.MapFrom(s => s.Supplier != null ? s.Supplier.Name : string.Empty))
            .ForMember(d => d.CustomerName, o => o.MapFrom(s => s.Customer != null ? s.Customer.Name : string.Empty))
            .ForMember(d => d.PartnerName, o => o.MapFrom(s => ResolveImportPartnerName(s)));

        CreateMap<Receipt, ReceiptDto>()
            .ForMember(d => d.Warehouse, o => o.MapFrom(s => s.Warehouse ?? "warehouse1"))
            .ForMember(d => d.CustomerName, o => o.MapFrom(s => s.Customer != null ? s.Customer.Name : null))
            .ForMember(d => d.CustomerCode, o => o.MapFrom(s => s.Customer != null ? s.Customer.Code : null))
            .ForMember(d => d.SupplierName, o => o.MapFrom(s => s.Supplier != null ? s.Supplier.Name : null))
            .ForMember(d => d.SupplierCode, o => o.MapFrom(s => s.Supplier != null ? s.Supplier.Code : null));

        CreateMap<Payment, PaymentDto>()
            .ForMember(d => d.Warehouse, o => o.MapFrom(s => s.Warehouse ?? "warehouse1"))
            .ForMember(d => d.SupplierName, o => o.MapFrom(s => s.Supplier != null ? s.Supplier.Name : null))
            .ForMember(d => d.SupplierCode, o => o.MapFrom(s => s.Supplier != null ? s.Supplier.Code : null))
            .ForMember(d => d.CustomerName, o => o.MapFrom(s => s.Customer != null ? s.Customer.Name : null))
            .ForMember(d => d.CustomerCode, o => o.MapFrom(s => s.Customer != null ? s.Customer.Code : null));

        CreateMap<Owner, OwnerDto>();
        CreateMap<User, UserDto>();
        CreateMap<AuditLog, AuditLogDto>();
        CreateMap<LoginHistory, LoginHistoryDto>();

        CreateMap<Product, DashboardLowStockProductDto>();

        CreateMap<ExportVoucher, DashboardRecentExportDto>()
            .ForMember(d => d.CustomerName, o => o.MapFrom(s => s.Customer != null ? s.Customer.Name : string.Empty))
            .ForMember(d => d.PartnerName, o => o.MapFrom(s => ResolveExportPartnerName(s)));

        CreateMap<ImportVoucher, DashboardRecentImportDto>()
            .ForMember(d => d.SupplierName, o => o.MapFrom(s => s.Supplier != null ? s.Supplier.Name : string.Empty))
            .ForMember(d => d.PartnerName, o => o.MapFrom(s => ResolveImportPartnerName(s)));
    }

    private static List<ProductUnitDto> MapProductUnits(Product p)
    {
        if (p.Units != null && p.Units.Count > 0)
        {
            return p.Units.OrderBy(u => u.ConversionRate).Select(u => new ProductUnitDto
            {
                Id = u.Id,
                ProductId = u.ProductId,
                UnitName = u.UnitName,
                ConversionRate = u.ConversionRate,
                IsBaseUnit = u.IsBaseUnit,
                Barcode = u.Barcode,
                RetailPrice = u.RetailPrice > 0 ? u.RetailPrice : (u.ConversionRate * p.RetailPrice),
                WholesalePrice = u.WholesalePrice > 0 ? u.WholesalePrice : (u.ConversionRate * p.WholesalePrice),
                CanSell = u.CanSell
            }).ToList();
        }

        return new List<ProductUnitDto>
        {
            new()
            {
                ProductId = p.Id,
                UnitName = !string.IsNullOrWhiteSpace(p.Uom) ? p.Uom : "Cái",
                ConversionRate = 1,
                IsBaseUnit = true,
                RetailPrice = p.RetailPrice,
                WholesalePrice = p.WholesalePrice,
                CanSell = true
            }
        };
    }

    private static Dictionary<string, decimal> MapCustomerWarehouseDebts(Customer c) =>
        c.WarehouseDebts != null && c.WarehouseDebts.Count > 0
            ? c.WarehouseDebts.ToDictionary(w => w.Warehouse, w => w.Debt, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, decimal> MapSupplierWarehouseDebts(Supplier s) =>
        s.WarehouseDebts != null && s.WarehouseDebts.Count > 0
            ? s.WarehouseDebts.ToDictionary(w => w.Warehouse, w => w.Debt, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

    private static bool IsExportSupplier(ExportVoucher v) =>
        v.PartnerType == "supplier" || (!v.CustomerId.HasValue && v.SupplierId.HasValue);

    private static string ResolveExportPartnerType(ExportVoucher v) =>
        IsExportSupplier(v) ? "supplier" : "customer";

    private static string ResolveExportPartnerName(ExportVoucher v) =>
        IsExportSupplier(v) ? (v.Supplier?.Name ?? string.Empty) : (v.Customer?.Name ?? string.Empty);

    private static decimal ResolveExportPartnerDebt(ExportVoucher v) =>
        IsExportSupplier(v) ? (v.Supplier?.Debt ?? 0) : (v.Customer?.Debt ?? 0);

    private static bool IsImportCustomer(ImportVoucher v) =>
        v.PartnerType == "customer" || (!v.SupplierId.HasValue && v.CustomerId.HasValue);

    private static string ResolveImportPartnerType(ImportVoucher v) =>
        IsImportCustomer(v) ? "customer" : "supplier";

    private static string ResolveImportPartnerName(ImportVoucher v) =>
        IsImportCustomer(v) ? (v.Customer?.Name ?? string.Empty) : (v.Supplier?.Name ?? string.Empty);
}
