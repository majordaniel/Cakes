namespace CakeShop.Application.Abstractions;

public interface ICurrentUser
{
    string? UserId { get; }
    string? RealUserId => UserId;
    string? ImpersonatedUserId => null;
    string? ImpersonationSessionId => null;
}
