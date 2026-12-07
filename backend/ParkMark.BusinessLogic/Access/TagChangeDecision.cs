using ParkMark.Models;

namespace ParkMark.BusinessLogic.Access;

/// <summary>Исход решения о смене собственной метки.</summary>
public enum TagChangeOutcome
{
    /// <summary>Метку нужно поставить или снять.</summary>
    Change,

    /// <summary>Метка уже в нужном состоянии; менять и писать историю не нужно.</summary>
    NoChange,

    /// <summary>Менять метку нельзя.</summary>
    Denied
}

/// <summary>Причина отказа в смене метки.</summary>
public enum TagChangeDenial
{
    /// <summary>У пользователя действующая бронь или занятое место.</summary>
    ActiveState
}

/// <summary>Решение о смене собственной метки; причина отказа задана только при отказе.</summary>
public sealed class TagChangeDecision
{
    private TagChangeDecision(TagChangeOutcome outcome, UserTag tag, bool enabled, TagChangeDenial? denial)
    {
        Outcome = outcome;
        Tag = tag;
        Enabled = enabled;
        Denial = denial;
    }

    /// <summary>Исход решения.</summary>
    public TagChangeOutcome Outcome { get; }

    /// <summary>Метка, о которой принято решение.</summary>
    public UserTag Tag { get; }

    /// <summary>
    /// Запрошенное состояние метки: для <see cref="TagChangeOutcome.Change"/> координация устанавливает его,
    /// для <see cref="TagChangeOutcome.NoChange"/> метка уже в нём, для <see cref="TagChangeOutcome.Denied"/> оно не применяется.
    /// </summary>
    public bool Enabled { get; }

    /// <summary>Причина отказа; задана только для <see cref="TagChangeOutcome.Denied"/>.</summary>
    public TagChangeDenial? Denial { get; }

    /// <summary>Метку нужно перевести в состояние <paramref name="enabled"/>.</summary>
    public static TagChangeDecision Change(UserTag tag, bool enabled) =>
        new(TagChangeOutcome.Change, tag, enabled, null);

    /// <summary>Метка уже в состоянии <paramref name="enabled"/>.</summary>
    public static TagChangeDecision NoChange(UserTag tag, bool enabled) =>
        new(TagChangeOutcome.NoChange, tag, enabled, null);

    /// <summary>Перевести метку в состояние <paramref name="enabled"/> нельзя по указанной причине.</summary>
    public static TagChangeDecision Denied(UserTag tag, bool enabled, TagChangeDenial denial) =>
        new(TagChangeOutcome.Denied, tag, enabled, denial);
}
