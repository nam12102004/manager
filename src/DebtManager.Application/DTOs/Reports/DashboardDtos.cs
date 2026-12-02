namespace DebtManager.Application.DTOs.Reports;

public class DashboardResponseDto
{
    public DashboardMetricsDto Metrics { get; set; } = new();
    public List<DashboardWarehouseStatDto> WarehouseStats { get; set; } = new();
    public List<DashboardLowStockProductDto> LowStockProducts { get; set; } = new();
    public List<DashboardRecentExportDto> RecentExports { get; set; } = new();
    public List<DashboardRecentImportDto> RecentImports { get; set; } = new();
    public List<DashboardActivityDto> RecentActivities { get; set; } = new();
}

public class DashboardMetricsDto
{
    public decimal TotalAllStock { get; set; }
    public decimal TotalStockValue { get; set; }
    public decimal TotalReceivables { get; set; }
    public decimal TotalPayables { get; set; }
    public decimal TotalReceivedMonth { get; set; }
    public decimal TotalPaidMonth { get; set; }
    public decimal NetCashflow { get; set; }
    public int ProductCount { get; set; }
    public int CustomerCount { get; set; }
    public int SupplierCount { get; set; }
    public int DebtCustomerCount { get; set; }
    public int DebtSupplierCount { get; set; }
}

public class DashboardWarehouseStatDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string Color { get; set; } = "primary";
    public string Address { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public decimal Stock { get; set; }
    public int ProductCount { get; set; }
    public int Percent { get; set; }
}

public class DashboardLowStockProductDto
{
    public int Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal TotalStock { get; set; }
    public decimal ReorderPoint { get; set; }
}

public class DashboardRecentExportDto
{
    public long Id { get; set; }
    public string VoucherNumber { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string PartnerName { get; set; } = string.Empty;
    public string Warehouse { get; set; } = string.Empty;
    public decimal TotalSale { get; set; }
    public DateTime Date { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class DashboardRecentImportDto
{
    public long Id { get; set; }
    public string VoucherNumber { get; set; } = string.Empty;
    public int? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string PartnerName { get; set; } = string.Empty;
    public string Warehouse { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public DateTime Date { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class DashboardActivityDto
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; }
    public string Status { get; set; } = string.Empty;
}
