using ParkMark.BusinessLogic.Access;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Повторная проверка роли в координации: даже если входной слой пропустил запрос, административную операцию
/// выполняет только администратор.
/// </summary>
internal sealed class AccessGuard(IUserRepository users, IUserAccessRules access)
{
    private static readonly IReadOnlySet<UserRole> AdminOnly = new HashSet<UserRole> { UserRole.Admin };

    /// <summary>
    /// Возвращает администратора по идентификатору или <see langword="null"/>, если пользователя нет или он не
    /// администратор: сценарий отвечает <see cref="CoordinationErrorCodes.Forbidden"/>.
    /// </summary>
    public async Task<User?> FindAdminAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct);
        return user is not null && IsAdmin(user) ? user : null;
    }

    /// <summary>Проверяет, что у пользователя роль администратора.</summary>
    public bool IsAdmin(User user) => access.CheckAccess(user, AdminOnly).Outcome == AccessOutcome.Allowed;
}
