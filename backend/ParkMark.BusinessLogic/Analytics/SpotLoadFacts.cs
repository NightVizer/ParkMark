using ParkMark.Models;

namespace ParkMark.BusinessLogic.Analytics;

/// <summary>
/// Состояние одного места на начало интервала, восстановленное координацией из истории и конфигурации парковки.
/// Скрытое закрепление брони сюда не входит: место из вместимости оно не исключает.
/// </summary>
public sealed class SpotLoadFacts
{
    /// <summary>Создаёт состояние места на начало интервала.</summary>
    /// <param name="spotId">Место.</param>
    /// <param name="status">Статус места.</param>
    /// <param name="isActive">Активно ли место (не закрыто администратором).</param>
    public SpotLoadFacts(Guid spotId, SpotStatus status, bool isActive)
    {
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));

        SpotId = spotId;
        Status = status;
        IsActive = isActive;
    }

    /// <summary>Место.</summary>
    public Guid SpotId { get; }

    /// <summary>Статус места.</summary>
    public SpotStatus Status { get; }

    /// <summary>Активно ли место (не закрыто администратором).</summary>
    public bool IsActive { get; }
}
