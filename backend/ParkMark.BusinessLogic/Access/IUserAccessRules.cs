using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Access;

/// <summary>Внешний контракт допуска пользователя к операции. Организация в системе одна и не проверяется.</summary>
public interface IUserAccessRules
{
    /// <summary>Проверяет, что роль пользователя входит в разрешённые; иначе отказ «роль не разрешена».</summary>
    AccessDecision CheckAccess(User actor, IReadOnlySet<UserRole> allowedRoles);
}
