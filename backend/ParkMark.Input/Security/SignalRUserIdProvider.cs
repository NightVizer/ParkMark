using Microsoft.AspNetCore.SignalR;

namespace ParkMark.Input.Security;

/// <summary>Привязывает подключения SignalR к ID пользователя из подписанного access-токена ParkMark.</summary>
internal sealed class SignalRUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) =>
        Guid.TryParse(connection.User?.FindFirst(SessionClaims.UserId)?.Value, out var userId) && userId != Guid.Empty
            ? userId.ToString("D")
            : null;
}
