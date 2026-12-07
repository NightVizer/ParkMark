using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Access;

/// <summary>
/// Факты об активной брони и занятом месте пользователя на том же снимке, что и остальные входные данные.
/// Единственное определение активного состояния для правил брони, парковки, офлайна и меток.
/// </summary>
public sealed class ActorState
{
    /// <summary>Создаёт факты о пользователе; координация передаёт факты, а не готовый вывод об активном состоянии.</summary>
    /// <param name="user">Пользователь, для которого принимается решение.</param>
    /// <param name="activeBookingId">Бронь пользователя в статусе Active, ExtensionOffered или Assigned.</param>
    /// <param name="occupiedSpotId">Место, где пользователь указан занявшим (статус Occupied или Questioned).</param>
    public ActorState(User user, Guid? activeBookingId, Guid? occupiedSpotId)
    {
        ArgumentNullException.ThrowIfNull(user);
        User = user;
        ActiveBookingId = activeBookingId;
        OccupiedSpotId = occupiedSpotId;
    }

    /// <summary>Пользователь; правила его только читают.</summary>
    public User User { get; }

    /// <summary>Действующая бронь пользователя, если она есть.</summary>
    public Guid? ActiveBookingId { get; }

    /// <summary>Занятое пользователем место, если оно есть.</summary>
    public Guid? OccupiedSpotId { get; }

    /// <summary>У пользователя есть действующая бронь или занятое место.</summary>
    public bool HasActiveState => ActiveBookingId is not null || OccupiedSpotId is not null;
}
