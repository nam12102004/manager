using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories.Models;

public class PagedListModel<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
}

public class ProductPagedQueryResult
{
    public List<Product> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalStockQty { get; set; }
    public decimal TotalCostVal { get; set; }
    public decimal TotalWholesaleVal { get; set; }
    public decimal TotalRetailVal { get; set; }
    public Dictionary<string, int> CategoryCounts { get; set; } = new();
    public Dictionary<string, int> SupplierCounts { get; set; } = new();
}

public class ProductWarehouseFlowItem
{
    public int ProductId { get; set; }
    public string Warehouse { get; set; } = string.Empty;
    public decimal Qty { get; set; }
    public decimal Amount { get; set; }
}

public class CustomerPagedQueryResult
{
    public List<Customer> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalReceivables { get; set; }
    public decimal TotalPayables { get; set; }
}

public class SupplierPagedQueryResult
{
    public List<Supplier> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalPayables { get; set; }
    public decimal TotalPrepaid { get; set; }
}

public class PartnerAmountByWarehouseItem
{
    public int PartnerId { get; set; }
    public decimal Amount { get; set; }
    public string Warehouse { get; set; } = string.Empty;
}

public class PartnerAmountItem
{
    public int PartnerId { get; set; }
    public decimal Amount { get; set; }
}

public class ExportPagedQueryResult
{
    public List<ExportVoucher> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalSale { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal TotalDebt { get; set; }
    public decimal TotalCost { get; set; }
}

public class ImportPagedQueryResult
{
    public List<ImportVoucher> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal TotalDebt { get; set; }
}

public class ReceiptPagedQueryResult
{
    public List<Receipt> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalAmount { get; set; }
}

public class PaymentPagedQueryResult
{
    public List<Payment> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public decimal TotalAmount { get; set; }
}

public class EmployeeExportStatItem
{
    public int EmployeeId { get; set; }
    public int Count { get; set; }
    public decimal TotalValue { get; set; }
}

public class SalesExportRecord
{
    public DateTime Date { get; set; }
    public string VoucherNumber { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public string CustomerCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public int? EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Warehouse { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
    public decimal Price { get; set; }
}

public class PurchaseImportRecord
{
    public DateTime Date { get; set; }
    public string VoucherNumber { get; set; } = string.Empty;
    public int? SupplierId { get; set; }
    public string SupplierCode { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string Warehouse { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
    public decimal Price { get; set; }
}

public class CashflowReceiptRecord
{
    public DateTime Date { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Method { get; set; }
    public string? Notes { get; set; }
    public bool IsCustomer { get; set; }
    public int PartnerId { get; set; }
    public string PartnerCode { get; set; } = string.Empty;
    public string PartnerName { get; set; } = string.Empty;
}

public class CashflowPaymentRecord
{
    public DateTime Date { get; set; }
    public string PaymentNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Method { get; set; }
    public string? Notes { get; set; }
    public bool IsCustomer { get; set; }
    public int PartnerId { get; set; }
    public string PartnerCode { get; set; } = string.Empty;
    public string PartnerName { get; set; } = string.Empty;
}
