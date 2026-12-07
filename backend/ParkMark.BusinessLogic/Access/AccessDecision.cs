namespace ParkMark.BusinessLogic.Access;

/// <summary>Исход проверки доступа.</summary>
public enum AccessOutcome
{
    /// <summary>Пользователь допущен к операции.</summary>
    Allowed,

    /// <summary>Пользователю отказано; причина указана в решении.</summary>
    Denied
}

/// <summary>Причина отказа в доступе.</summary>
public enum AccessDenialReason
{
    /// <summary>Роль пользователя не входит в разрешённые для операции.</summary>
    RoleNotAllowed
}

/// <summary>Решение о допуске пользователя к операции; причина задана только при отказе.</summary>
public sealed class AccessDecision
{
    private AccessDecision(AccessOutcome outcome, AccessDenialReason? denialReason)
    {
        Outcome = outcome;
        DenialReason = denialReason;
    }

    /// <summary>Исход проверки.</summary>
    public AccessOutcome Outcome { get; }

    /// <summary>Причина отказа; задана только для <see cref="AccessOutcome.Denied"/>.</summary>
    public AccessDenialReason? DenialReason { get; }

    /// <summary>Допуск.</summary>
    public static AccessDecision Allowed { get; } = new(AccessOutcome.Allowed, null);

    /// <summary>Отказ с указанной причиной.</summary>
    public static AccessDecision Denied(AccessDenialReason reason) => new(AccessOutcome.Denied, reason);
}
