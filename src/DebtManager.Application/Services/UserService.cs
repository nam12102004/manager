using System.Security.Cryptography;
using System.Text;
using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Users;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class UserService : IUserService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public UserService(IUnitOfWork uow, IMapper mapper, IAuditService auditService, ICurrentUserService currentUser)
    {
        _uow = uow;
        _mapper = mapper;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<List<UserDto>> GetUsersAsync(CancellationToken ct = default)
    {
        var users = await _uow.Users.GetAllOrderedDescAsync(ct);
        return _mapper.Map<List<UserDto>>(users);
    }

    public async Task<PagedResult<UserDto>> GetPagedUsersAsync(string? search = null, int page = 1, int pageSize = 15, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = pageSize > 0 ? pageSize : 15;

        var paged = await _uow.Users.GetPagedAsync(search, page, pageSize, ct);

        return new PagedResult<UserDto>
        {
            Items = _mapper.Map<List<UserDto>>(paged.Items),
            TotalCount = paged.TotalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<UserDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var user = await _uow.Users.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy tài khoản với ID {id}");

        return _mapper.Map<UserDto>(user);
    }

    public async Task<UserDto> CreateUserAsync(CreateUserDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Username))
        {
            throw new ValidationException("Tên đăng nhập không được để trống");
        }

        if (dto.Username.Trim().Length < 3)
        {
            throw new ValidationException("Tên đăng nhập phải có ít nhất 3 ký tự");
        }

        if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 6)
        {
            throw new ValidationException("Mật khẩu phải có ít nhất 6 ký tự");
        }

        var trimmedUsername = dto.Username.Trim();
        var exists = await _uow.Users.ExistsByUsernameAsync(trimmedUsername, ct);
        if (exists)
        {
            throw new ValidationException($"Tên đăng nhập '{trimmedUsername}' đã tồn tại trên hệ thống");
        }

        var role = string.IsNullOrWhiteSpace(dto.Role) ? "nv" : dto.Role.Trim().ToLower();
        if (role != "admin" && role != "nv")
        {
            role = "nv";
        }

        var user = new User
        {
            Username = trimmedUsername,
            PasswordHash = HashPassword(dto.Password),
            Role = role,
            CreatedAt = DateTime.UtcNow
        };

        await _uow.Users.AddAsync(user, ct);
        await _uow.SaveChangesAsync(ct);

        var roleLabel = role == "admin" ? "Quản trị viên" : "Nhân viên";
        await _auditService.SafeLogAsync(
            _currentUser,
            "CREATE",
            "User",
            user.Username,
            $"Tài khoản: {user.Username} ({roleLabel})",
            $"Tạo tài khoản {roleLabel} mới: {user.Username}",
            ct);

        return _mapper.Map<UserDto>(user);
    }

    public async Task<bool> ChangePasswordAsync(int id, ChangePasswordDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 6)
        {
            throw new ValidationException("Mật khẩu mới phải có ít nhất 6 ký tự");
        }

        var user = await _uow.Users.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy tài khoản với ID {id}");

        user.PasswordHash = HashPassword(dto.NewPassword);
        _uow.Users.Update(user);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "UPDATE",
            "User",
            user.Username,
            $"Tài khoản: {user.Username}",
            $"Đổi mật khẩu cho tài khoản: {user.Username}",
            ct);

        return true;
    }

    public async Task<bool> UpdateRoleAsync(int id, UpdateUserRoleDto dto, CancellationToken ct = default)
    {
        var user = await _uow.Users.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy tài khoản với ID {id}");

        var role = string.IsNullOrWhiteSpace(dto.Role) ? "nv" : dto.Role.Trim().ToLower();
        if (role != "admin" && role != "nv")
        {
            role = "nv";
        }

        user.Role = role;
        _uow.Users.Update(user);
        await _uow.SaveChangesAsync(ct);

        var roleLabel = role == "admin" ? "Quản trị viên" : "Nhân viên";
        await _auditService.SafeLogAsync(
            _currentUser,
            "UPDATE_ROLE",
            "User",
            user.Username,
            $"Tài khoản: {user.Username}",
            $"Cập nhật quyền tài khoản {user.Username} thành: {roleLabel}",
            ct);

        return true;
    }

    public async Task<bool> DeleteUserAsync(int id, CancellationToken ct = default)
    {
        var user = await _uow.Users.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy tài khoản với ID {id}");

        if (user.Username.ToLower() == "admin")
        {
            throw new ValidationException("Không thể xóa tài khoản Quản trị viên mặc định (admin)");
        }

        var username = user.Username;
        _uow.Users.Remove(user);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "DELETE",
            "User",
            username,
            $"Tài khoản: {username}",
            $"Xóa tài khoản người dùng: {username}",
            ct);

        return true;
    }

    private static string HashPassword(string password)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(bytes);
    }
}
