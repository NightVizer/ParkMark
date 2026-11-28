namespace ParkMark.Models;

public class AdminAction
{
    private Guid Id { get; }

    private Guid AdminId { get; set; }

    private Guid SpotId { get; set; }

    private AdminActionKind Action { get; set; }

    private string? Reason { get; set; }

    /// <summary>Создаёт административное действие, сохраняет его тип, причину и идентификаторы администратора и места.</summary>
    private AdminAction(Guid adminId, Guid spotId, AdminActionKind action, string reason)
    {
        Id = Guid.NewGuid();
        AdminId = adminId;
        SpotId = spotId;
        Action = action;
        Reason = reason;
    }

    /// <summary>Проверяет параметры и создаёт административное действие для указанного места.</summary>
    public static AdminAction Create(Guid adminId, Guid spotId, AdminActionKind action, string? reason)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор администратора.", nameof(adminId));
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
        if (!Enum.IsDefined(action))
            throw new ArgumentOutOfRangeException(nameof(action));

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new AdminAction(adminId, spotId, action, reason);
    }

    /// <summary>Возвращает идентификатор места, к которому относится административное действие.</summary>
    public Guid GetTargetSpotId() => SpotId;
}
