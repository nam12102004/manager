using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Employees;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Application.Mappings;
using DebtManager.Application.Services.Exports.Builders;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class EmployeeService : IEmployeeService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public EmployeeService(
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

    public async Task<List<EmployeeDto>> GetEmployeesAsync(
        string? search = null,
        string? month = null,
        string? date = null,
        string? fromDate = null,
        string? toDate = null,
        CancellationToken ct = default)
    {
        var employees = await _uow.Employees.GetListAsync(search, ct);
        if (employees.Count == 0)
        {
            return new List<EmployeeDto>();
        }

        var empIds = employees.Select(e => e.Id).ToList();
        var stats = await _uow.ExportVouchers.GetEmployeeExportStatsAsync(empIds, month, date, fromDate, toDate, ct);

        return employees.Select(e =>
        {
            stats.TryGetValue(e.Id, out var st);
            return _mapper.Map<EmployeeDto>(new EmployeeWithStatsSource(e, st?.Count ?? 0, st?.TotalValue ?? 0));
        }).ToList();
    }

    public async Task<EmployeeDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var employee = await _uow.Employees.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy nhân viên có ID {id}");

        var stat = await _uow.ExportVouchers.GetSingleEmployeeExportStatAsync(id, ct);
        return _mapper.Map<EmployeeDto>(new EmployeeWithStatsSource(employee, stat?.Count ?? 0, stat?.TotalValue ?? 0));
    }

    public async Task<EmployeeDto> CreateEmployeeAsync(CreateEmployeeDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Tên nhân viên không được để trống");
        }

        var name = dto.Name.Trim();
        var existing = await _uow.Employees.ExistsByNameAsync(name, ct);
        if (existing)
        {
            throw new BusinessRuleException($"Nhân viên '{name}' đã tồn tại trong hệ thống");
        }

        var employee = new Employee
        {
            Name = name,
            Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim(),
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await _uow.Employees.AddAsync(employee, ct);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "CREATE",
            "Employee",
            employee.Id.ToString(),
            $"Nhân viên: {employee.Name}",
            $"Thêm nhân viên mới: {employee.Name}",
            ct);

        return _mapper.Map<EmployeeDto>(new EmployeeWithStatsSource(employee, 0, 0));
    }

    public async Task<bool> DeleteEmployeeAsync(int id, CancellationToken ct = default)
    {
        var employee = await _uow.Employees.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy nhân viên có ID {id}");

        var linkedVouchers = await _uow.ExportVouchers.GetByEmployeeIdAsync(id, ct);
        foreach (var v in linkedVouchers)
        {
            if (string.IsNullOrWhiteSpace(v.EmployeeName))
            {
                v.EmployeeName = employee.Name;
            }
            v.EmployeeId = null;
            _uow.ExportVouchers.Update(v);
        }

        var employeeName = employee.Name;
        _uow.Employees.Remove(employee);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "DELETE",
            "Employee",
            id.ToString(),
            $"Nhân viên: {employeeName}",
            $"Xóa nhân viên: {employeeName}",
            ct);

        return true;
    }

    public Task<(byte[] Bytes, string FileName)> ExportEmployeeSalesExcelAsync(
        int? employeeId = null,
        string? month = null,
        string? date = null,
        string? fromDate = null,
        string? toDate = null,
        CancellationToken ct = default) =>
        EmployeeSalesExcelBuilder.BuildAsync(_uow, employeeId, month, date, fromDate, toDate, ct);
}
