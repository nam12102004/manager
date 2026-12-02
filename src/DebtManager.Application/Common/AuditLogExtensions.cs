using DebtManager.Application.Interfaces;

namespace DebtManager.Application.Common;

public static class AuditLogExtensions
{
    public static async Task SafeLogAsync(
        this IAuditService auditService,
        ICurrentUserService currentUser,
        string action,
        string entityName,
        string entityId,
        string entityDisplayName,
        string? details,
        CancellationToken ct = default)
    {
        try
        {
            await auditService.LogActivityAsync(
                action,
                entityName,
                entityId,
                entityDisplayName,
                details,
                currentUser.Username,
                currentUser.IpAddress,
                ct);
        }
        catch
        {
            // Never let audit logging failure break a committed business operation
        }
    }
}
