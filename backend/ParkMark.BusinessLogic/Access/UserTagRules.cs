using ParkMark.Models;

namespace ParkMark.BusinessLogic.Access;

/// <summary>
/// Реализует <see cref="IUserTagRules"/>. Порядок проверки: метка уже в нужном состоянии — «менять не нужно»
/// (повтор допустим и при активном состоянии); иначе активное состояние — отказ; иначе — смена.
/// </summary>
internal sealed class UserTagRules : IUserTagRules
{
    /// <inheritdoc />
    public TagChangeDecision ChangeOwnTag(ActorState actor, UserTag tag, bool enable)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (actor.User.HasTag(tag) == enable)
            return TagChangeDecision.NoChange(tag, enable);

        if (actor.HasActiveState)
            return TagChangeDecision.Denied(tag, enable, TagChangeDenial.ActiveState);

        return TagChangeDecision.Change(tag, enable);
    }
}
