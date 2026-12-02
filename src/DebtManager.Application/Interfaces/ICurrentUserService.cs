namespace DebtManager.Application.Interfaces;

public interface ICurrentUserService
{
    string Username { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
}
