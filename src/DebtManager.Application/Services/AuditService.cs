using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.DTOs.Audit;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class AuditService : IAuditService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public AuditService(IUnitOfWork uow, IMapper mapper)
    {
        _uow = uow;
        _mapper = mapper;
    }

    public async Task<AuditLogDto> LogActivityAsync(
        string action,
        string entityName,
        string entityId,
        string entityDisplayName,
        string? details,
        string username = "admin",
        string? ipAddress = null,
        CancellationToken ct = default)
    {
        var log = new AuditLog
        {
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            EntityDisplayName = entityDisplayName,
            Details = details,
            Username = string.IsNullOrWhiteSpace(username) ? "admin" : username.Trim(),
            IpAddress = ipAddress,
            CreatedAt = DateTime.UtcNow
        };

        await _uow.AuditLogs.AddAsync(log, ct);
        await _uow.SaveChangesAsync(ct);

        return _mapper.Map<AuditLogDto>(log);
    }

    public async Task<List<AuditLogDto>> GetAuditLogsAsync(
        string? entityName = null,
        string? action = null,
        string? username = null,
        string? q = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var logs = await _uow.AuditLogs.GetListAsync(entityName, action, username, q, fromDate, toDate, limit, ct);
        return _mapper.Map<List<AuditLogDto>>(logs);
    }

    public async Task<LoginHistoryDto> LogLoginAsync(
        string username,
        bool isSuccess,
        string? ipAddress = null,
        string? userAgent = null,
        string? device = null,
        string? note = null,
        CancellationToken ct = default)
    {
        var history = new LoginHistory
        {
            Username = string.IsNullOrWhiteSpace(username) ? "unknown" : username.Trim(),
            IsSuccess = isSuccess,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            Device = device,
            Note = note ?? (isSuccess ? "Đăng nhập thành công" : "Đăng nhập thất bại"),
            LoginTime = DateTime.UtcNow
        };

        await _uow.LoginHistories.AddAsync(history, ct);
        await _uow.SaveChangesAsync(ct);

        return _mapper.Map<LoginHistoryDto>(history);
    }

    public async Task<List<LoginHistoryDto>> GetLoginHistoriesAsync(
        string? username = null,
        bool? isSuccess = null,
        string? q = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var histories = await _uow.LoginHistories.GetListAsync(username, isSuccess, q, limit, ct);
        return _mapper.Map<List<LoginHistoryDto>>(histories);
    }

    public async Task<PagedResult<AuditLogDto>> GetPagedAuditLogsAsync(
        string? entityName = null,
        string? action = null,
        string? username = null,
        string? q = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = pageSize > 0 ? pageSize : 15;

        var paged = await _uow.AuditLogs.GetPagedAsync(entityName, action, username, q, fromDate, toDate, page, pageSize, ct);

        return new PagedResult<AuditLogDto>
        {
            Items = _mapper.Map<List<AuditLogDto>>(paged.Items),
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<PagedResult<LoginHistoryDto>> GetPagedLoginHistoriesAsync(
        string? username = null,
        bool? isSuccess = null,
        string? q = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = pageSize > 0 ? pageSize : 15;

        var paged = await _uow.LoginHistories.GetPagedAsync(username, isSuccess, q, page, pageSize, ct);

        return new PagedResult<LoginHistoryDto>
        {
            Items = _mapper.Map<List<LoginHistoryDto>>(paged.Items),
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<AuditSummaryDto> GetSummaryStatsAsync(CancellationToken ct = default)
    {
        var todayStartUtc = DateTime.UtcNow.Date;
        var (totalEdits, editsToday, lastActive) = await _uow.AuditLogs.GetSummaryCountsAsync(todayStartUtc, ct);
        var (totalLogins, successfulLogins, failedLogins) = await _uow.LoginHistories.GetSummaryCountsAsync(ct);

        return new AuditSummaryDto
        {
            TotalEdits = totalEdits,
            EditsToday = editsToday,
            TotalLogins = totalLogins,
            SuccessfulLogins = successfulLogins,
            FailedLogins = failedLogins,
            LastActive = lastActive
        };
    }
}
