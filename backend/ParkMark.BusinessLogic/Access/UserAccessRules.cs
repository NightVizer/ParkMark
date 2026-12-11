using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Access;

/// <summary>Реализует <see cref="IUserAccessRules"/>: роль проверяется через <see cref="User.HasAccess"/>.</summary>
internal sealed class UserAccessRules : IUserAccessRules
{
    /// <inheritdoc />
    public AccessDecision CheckAccess(User actor, IReadOnlySet<UserRole> allowedRoles)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(allowedRoles);

        return allowedRoles.Any(actor.HasAccess)
            ? AccessDecision.Allowed
            : AccessDecision.Denied(AccessDenialReason.RoleNotAllowed);
    }
}
