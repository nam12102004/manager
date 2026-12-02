using System.Security.Cryptography;
using System.Text;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Auth;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class AuthService : IAuthService
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;

    public AuthService(IUnitOfWork uow, ICurrentUserService currentUser, IAuditService auditService)
    {
        _uow = uow;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw new ValidationException("Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu");
        }

        var usersCount = await _uow.Users.CountAsync(ct);
        if (usersCount == 0)
        {
            var adminUser = new User
            {
                Username = "admin",
                PasswordHash = HashPassword("admin123"),
                Role = "admin",
                CreatedAt = DateTime.UtcNow
            };
            await _uow.Users.AddAsync(adminUser, ct);
            await _uow.SaveChangesAsync(ct);
        }

        var trimmedUsername = request.Username.Trim();
        var user = await _uow.Users.GetByUsernameAsync(trimmedUsername, ct);

        if (user == null || !VerifyPassword(request.Password, user.PasswordHash))
        {
            try
            {
                await _uow.LoginHistories.AddAsync(new LoginHistory
                {
                    Username = trimmedUsername,
                    IsSuccess = false,
                    IpAddress = _currentUser.IpAddress,
                    UserAgent = _currentUser.UserAgent,
                    Device = request.Device,
                    Note = "Sai mật khẩu hoặc tài khoản không tồn tại",
                    LoginTime = DateTime.UtcNow
                }, ct);
                await _uow.SaveChangesAsync(ct);
            }
            catch { /* Ignore logging error */ }

            throw new UnauthorizedException("Tên đăng nhập hoặc mật khẩu không chính xác");
        }

        try
        {
            await _uow.LoginHistories.AddAsync(new LoginHistory
            {
                Username = user.Username,
                IsSuccess = true,
                IpAddress = _currentUser.IpAddress,
                UserAgent = _currentUser.UserAgent,
                Device = request.Device,
                Note = "Đăng nhập thành công vào hệ thống",
                LoginTime = DateTime.UtcNow
            }, ct);
            await _uow.SaveChangesAsync(ct);
        }
        catch { /* Ignore logging error */ }

        return new LoginResponseDto
        {
            Token = Guid.NewGuid().ToString("N"),
            Username = user.Username,
            Role = user.Role
        };
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        var username = _currentUser.Username;
        await _auditService.SafeLogAsync(
            _currentUser,
            "LOGOUT",
            "User",
            username,
            $"Tài khoản: {username}",
            "Đăng xuất khỏi phiên làm việc",
            ct);
    }

    private static string HashPassword(string password)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(bytes);
    }

    private static bool VerifyPassword(string password, string storedHash)
    {
        var hash = HashPassword(password);
        return hash == storedHash;
    }
}
