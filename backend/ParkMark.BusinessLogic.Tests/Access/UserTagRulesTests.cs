using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using Xunit;

namespace ParkMark.BusinessLogic.Tests.Access;

/// <summary>Проверяет решение о смене собственной метки через контракт <see cref="IUserTagRules"/>.</summary>
public sealed class UserTagRulesTests
{
    private readonly IUserTagRules _rules = BusinessLogicServices.Get<IUserTagRules>();

    /// <summary>Проверяет, что сотрудник без активного состояния может поставить себе отсутствующую метку.</summary>
    [Fact]
    public void MissingTagIsGrantedWithoutActiveState()
    {
        var actor = new ActorState(TestUsers.Create(), null, null);

        var decision = _rules.ChangeOwnTag(actor, UserTag.Disability, enable: true);

        Assert.Equal(TagChangeOutcome.Change, decision.Outcome);
        Assert.Equal(UserTag.Disability, decision.Tag);
        Assert.True(decision.Enabled);
        Assert.Null(decision.Denial);
    }

    /// <summary>Проверяет, что сотрудник без активного состояния может снять себе имеющуюся метку.</summary>
    [Fact]
    public void PresentTagIsRevokedWithoutActiveState()
    {
        var actor = new ActorState(TestUsers.Create(UserRole.Employee, UserTag.ElectricVehicle), null, null);

        var decision = _rules.ChangeOwnTag(actor, UserTag.ElectricVehicle, enable: false);

        Assert.Equal(TagChangeOutcome.Change, decision.Outcome);
        Assert.Equal(UserTag.ElectricVehicle, decision.Tag);
        Assert.False(decision.Enabled);
        Assert.Null(decision.Denial);
    }

    /// <summary>Проверяет, что другая метка пользователя не влияет на решение по запрошенной.</summary>
    [Fact]
    public void OtherTagDoesNotAffectDecision()
    {
        var actor = new ActorState(TestUsers.Create(UserRole.Employee, UserTag.ElectricVehicle), null, null);

        var decision = _rules.ChangeOwnTag(actor, UserTag.Disability, enable: true);

        Assert.Equal(TagChangeOutcome.Change, decision.Outcome);
        Assert.Equal(UserTag.Disability, decision.Tag);
        Assert.True(decision.Enabled);
    }

    /// <summary>Проверяет, что при действующей брони метку сменить нельзя: отказ «активное состояние».</summary>
    [Fact]
    public void ActiveBookingDeniesTagChange()
    {
        var actor = new ActorState(TestUsers.Create(), activeBookingId: Guid.NewGuid(), occupiedSpotId: null);

        var decision = _rules.ChangeOwnTag(actor, UserTag.Disability, enable: true);

        Assert.Equal(TagChangeOutcome.Denied, decision.Outcome);
        Assert.Equal(TagChangeDenial.ActiveState, decision.Denial);
        Assert.Equal(UserTag.Disability, decision.Tag);
        Assert.True(decision.Enabled);
    }

    /// <summary>Проверяет, что при занятом месте метку сменить нельзя: отказ «активное состояние».</summary>
    [Fact]
    public void OccupiedSpotDeniesTagChange()
    {
        var actor = new ActorState(TestUsers.Create(UserRole.Employee, UserTag.Disability),
            activeBookingId: null, occupiedSpotId: Guid.NewGuid());

        var decision = _rules.ChangeOwnTag(actor, UserTag.Disability, enable: false);

        Assert.Equal(TagChangeOutcome.Denied, decision.Outcome);
        Assert.Equal(TagChangeDenial.ActiveState, decision.Denial);
        Assert.Equal(UserTag.Disability, decision.Tag);
        Assert.False(decision.Enabled);
    }

    /// <summary>Проверяет, что уже поставленная метка даёт «менять не нужно» даже при активном состоянии.</summary>
    [Fact]
    public void AlreadyGrantedTagNeedsNoChangeEvenWithActiveState()
    {
        var actor = new ActorState(TestUsers.Create(UserRole.Employee, UserTag.Disability),
            activeBookingId: Guid.NewGuid(), occupiedSpotId: Guid.NewGuid());

        var decision = _rules.ChangeOwnTag(actor, UserTag.Disability, enable: true);

        Assert.Equal(TagChangeOutcome.NoChange, decision.Outcome);
        Assert.Equal(UserTag.Disability, decision.Tag);
        Assert.True(decision.Enabled);
        Assert.Null(decision.Denial);
    }

    /// <summary>Проверяет, что снятие отсутствующей метки даёт «менять не нужно».</summary>
    [Fact]
    public void AlreadyRevokedTagNeedsNoChange()
    {
        var actor = new ActorState(TestUsers.Create(), null, null);

        var decision = _rules.ChangeOwnTag(actor, UserTag.ElectricVehicle, enable: false);

        Assert.Equal(TagChangeOutcome.NoChange, decision.Outcome);
        Assert.Equal(UserTag.ElectricVehicle, decision.Tag);
        Assert.False(decision.Enabled);
        Assert.Null(decision.Denial);
    }

    /// <summary>Проверяет, что решение о смене метки не меняет метки переданного пользователя.</summary>
    [Fact]
    public void ChangeDecisionDoesNotChangeUser()
    {
        var user = TestUsers.Create(UserRole.Employee, UserTag.ElectricVehicle);
        var actor = new ActorState(user, null, null);

        _rules.ChangeOwnTag(actor, UserTag.Disability, enable: true);
        _rules.ChangeOwnTag(actor, UserTag.ElectricVehicle, enable: false);

        Assert.Equal([UserTag.ElectricVehicle], user.Tags);
    }

    /// <summary>Проверяет, что без фактов о пользователе решение не принимается.</summary>
    [Fact]
    public void ChangeOwnTagRequiresActor()
    {
        Assert.Throws<ArgumentNullException>(() => _rules.ChangeOwnTag(null!, UserTag.Disability, enable: true));
    }
}
