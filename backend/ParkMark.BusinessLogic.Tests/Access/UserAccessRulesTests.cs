using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Access;

/// <summary>Проверяет допуск пользователя по роли через контракт <see cref="IUserAccessRules"/>.</summary>
public sealed class UserAccessRulesTests
{
    private readonly IUserAccessRules _rules = BusinessLogicServices.Get<IUserAccessRules>();

    /// <summary>Проверяет, что пользователь с разрешённой ролью получает допуск без причины отказа.</summary>
    [Fact]
    public void AdminIsAllowedWhenAdminRoleIsAllowed()
    {
        var admin = TestUsers.Create(UserRole.Admin);

        var decision = _rules.CheckAccess(admin, new HashSet<UserRole> { UserRole.Admin });

        Assert.Equal(AccessOutcome.Allowed, decision.Outcome);
        Assert.Null(decision.DenialReason);
    }

    /// <summary>Проверяет, что сотруднику в административной операции отказано с причиной «роль не разрешена».</summary>
    [Fact]
    public void RoleOutsideAllowedSetIsDeniedWithRoleNotAllowed()
    {
        var employee = TestUsers.Create(UserRole.Employee);

        var decision = _rules.CheckAccess(employee, new HashSet<UserRole> { UserRole.Admin });

        Assert.Equal(AccessOutcome.Denied, decision.Outcome);
        Assert.Equal(AccessDenialReason.RoleNotAllowed, decision.DenialReason);
    }

    /// <summary>Проверяет, что достаточно совпадения с любой из разрешённых ролей.</summary>
    [Fact]
    public void AnyOfSeveralAllowedRolesIsAllowed()
    {
        var employee = TestUsers.Create(UserRole.Employee);

        var decision = _rules.CheckAccess(employee, new HashSet<UserRole> { UserRole.Admin, UserRole.Employee });

        Assert.Equal(AccessOutcome.Allowed, decision.Outcome);
        Assert.Null(decision.DenialReason);
    }

    /// <summary>Проверяет, что при пустом наборе разрешённых ролей отказано любому пользователю.</summary>
    [Fact]
    public void EmptyAllowedRolesDeniesEveryone()
    {
        var admin = TestUsers.Create(UserRole.Admin);

        var decision = _rules.CheckAccess(admin, new HashSet<UserRole>());

        Assert.Equal(AccessOutcome.Denied, decision.Outcome);
        Assert.Equal(AccessDenialReason.RoleNotAllowed, decision.DenialReason);
    }

    /// <summary>Проверяет, что проверка доступа не меняет роль и метки переданного пользователя.</summary>
    [Fact]
    public void CheckAccessDoesNotChangeUser()
    {
        var employee = TestUsers.Create(UserRole.Employee, UserTag.Disability);

        _rules.CheckAccess(employee, new HashSet<UserRole> { UserRole.Admin });

        Assert.Equal(UserRole.Employee, employee.Role);
        Assert.Equal([UserTag.Disability], employee.Tags);
    }

    /// <summary>Проверяет, что без пользователя или набора ролей решение не принимается.</summary>
    [Fact]
    public void CheckAccessRequiresUserAndAllowedRoles()
    {
        var employee = TestUsers.Create();

        Assert.Throws<ArgumentNullException>(() => _rules.CheckAccess(null!, new HashSet<UserRole>()));
        Assert.Throws<ArgumentNullException>(() => _rules.CheckAccess(employee, null!));
    }
}
