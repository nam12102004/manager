using DebtManager.Application.Interfaces;

namespace DebtManager.Api.Services;

public class HttpCurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpCurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string Username
    {
        get
        {
            var raw = _httpContextAccessor.HttpContext?.Request.Headers["X-Username"].FirstOrDefault();
            return string.IsNullOrWhiteSpace(raw) ? "admin" : raw.Trim();
        }
    }

    public string? IpAddress => _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent => _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString();
}
