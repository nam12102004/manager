using DebtManager.Application.Interfaces.Repositories.Models;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Interfaces.Repositories;

public interface IExportVoucherRepository : IRepository<ExportVoucher>
{
    Task<List<ExportVoucher>> GetListAsync(int? customerId, string? month, string? fromDate, string? toDate, string? warehouse, int? employeeId, string? search, int? supplierId, CancellationToken ct = default);
    Task<ExportPagedQueryResult> GetPagedAsync(int? customerId, string? month, string? date, string? fromDate, string? toDate, string? search, string? warehouse, int page, int pageSize, int? employeeId, int? supplierId, CancellationToken ct = default);
    Task<ExportVoucher?> GetByIdWithDetailsAsync(long id, CancellationToken ct = default);
    Task<ExportVoucher?> GetByIdWithItemsAsync(long id, CancellationToken ct = default);
    Task<List<PartnerAmountByWarehouseItem>> GetActiveForCustomerSummaryAsync(IReadOnlyCollection<int> customerIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<PartnerAmountByWarehouseItem>> GetActiveForSupplierSummaryAsync(IReadOnlyCollection<int> supplierIds, DateTime? startDate, DateTime? endDate, CancellationToken ct = default);
    Task<List<ExportVoucher>> GetActiveByCustomerAsync(int customerId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<List<ExportVoucher>> GetActiveBySupplierAsync(int supplierId, string? warehouse = null, DateTime? startDate = null, DateTime? endExclusive = null, CancellationToken ct = default);
    Task<decimal> SumActiveAfterDateAsync(int customerId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
    Task<decimal> SumActiveAfterDateBySupplierAsync(int supplierId, string? warehouse, DateTime endExclusive, CancellationToken ct = default);
    Task<List<ExportVoucher>> GetActiveWithItemsForSalesReportAsync(string? warehouse, DateTime? fromDate, DateTime? toDateInclusive, CancellationToken ct = default);
    Task<Dictionary<int, EmployeeExportStatItem>> GetEmployeeExportStatsAsync(IReadOnlyCollection<int> employeeIds, string? month, string? date, string? fromDate, string? toDate, CancellationToken ct = default);
    Task<EmployeeExportStatItem?> GetSingleEmployeeExportStatAsync(int employeeId, CancellationToken ct = default);
    Task<List<ExportVoucher>> GetByEmployeeIdAsync(int employeeId, CancellationToken ct = default);
    Task<List<ExportVoucher>> GetForEmployeeSalesExcelAsync(int? employeeId, string? month, string? date, string? fromDate, string? toDate, CancellationToken ct = default);
    Task<DateTime?> GetEarliestActiveDateAsync(CancellationToken ct = default);
    Task<List<ExportVoucher>> GetAllWithDetailsNoTrackingAsync(CancellationToken ct = default);
    Task<List<ExportVoucher>> GetRecentInMonthAsync(DateTime start, DateTime endExclusive, int take = 6, CancellationToken ct = default);
}
