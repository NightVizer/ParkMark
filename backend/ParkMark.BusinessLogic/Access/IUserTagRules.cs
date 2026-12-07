using ParkMark.Models;

namespace ParkMark.BusinessLogic.Access;

/// <summary>
/// Внешний контракт смены собственной метки. Координация применяет решение через
/// <c>User.GrantTag</c> / <c>User.RevokeTag</c> на том же снимке, на котором собран <see cref="ActorState"/>.
/// </summary>
public interface IUserTagRules
{
    /// <summary>Решает, нужно ли и можно ли перевести собственную метку пользователя в состояние <paramref name="enable"/>.</summary>
    TagChangeDecision ChangeOwnTag(ActorState actor, UserTag tag, bool enable);
}
