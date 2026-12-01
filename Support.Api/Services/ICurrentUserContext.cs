namespace Support.Api.Services;

// Надає інформацію про автентифікацію та ID користувача, якщо він доступний.
public interface ICurrentUserContext
{
    bool IsAuthenticated { get; }
    string? UserId { get; }
}
