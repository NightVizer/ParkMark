using Microsoft.IdentityModel.JsonWebTokens;
using ParkMark.Models;

namespace ParkMark.Input.Security;

/// <summary>Имена claims access-токена.</summary>
internal static class SessionClaims
{
    /// <summary>ID пользователя.</summary>
    public const string UserId = JwtRegisteredClaimNames.Sub;

    /// <summary>Роль пользователя: имя значения <see cref="UserRole"/>.</summary>
    public const string Role = "role";
}
