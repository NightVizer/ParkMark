using ParkMark.BusinessLogic.Access;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Допустимость места. Допуск по меткам и физическую доступность определяет только
/// <see cref="ParkingSpot.IsAvailableFor"/>; правило добавляет закрепление. Скрытое закрепление брони входит в N.
/// </summary>
internal sealed class SpotEligibilityRules
{
    /// <summary>Единственное определение свободной вместимости без учёта меток: активное и свободное место.</summary>
    public bool IsFreeCapacity(SpotStatus status, bool isActive) => isActive && status == SpotStatus.Free;

    /// <summary>Место входит во вместимость и допустимо по меткам пользователя; закрепление не учитывается.</summary>
    public bool IsUsableBy(User user, SpotFacts facts) =>
        facts.Spot.IsAvailableFor(user.Tags) && IsFreeCapacity(facts.Spot.Status, facts.Spot.IsActive);

    /// <summary>Место подходит пользователю и не закреплено за другой бронью.</summary>
    public bool IsCandidate(User user, SpotFacts facts, Guid? ownBookingId) =>
        IsUsableBy(user, facts) && (facts.HeldBookingId is null || facts.HeldBookingId == ownBookingId);

    /// <summary>
    /// Общий допуск к занятию места сотрудником — для «Занял» и назначения администратором. Причины в порядке
    /// проверки: «уже занимает место», «недоступно» (место не входит во вместимость), «нет метки»; <c>null</c> —
    /// занять можно. Действующая бронь занятию не мешает.
    /// </summary>
    public SpotRuleDenial? OccupyDenial(ActorState actor, SpotFacts facts)
    {
        if (actor.OccupiedSpotId is not null)
            return SpotRuleDenial.AlreadyOccupying;
        if (!IsFreeCapacity(facts.Spot.Status, facts.Spot.IsActive))
            return SpotRuleDenial.Unavailable;
        if (!IsUsableBy(actor.User, facts))
            return SpotRuleDenial.MissingTag;
        return null;
    }

    /// <summary>Чужая бронь, закрепление которой снимает занятие места сотрудником; своё закрепление не вытесняется.</summary>
    public Guid? DisplacedHold(ActorState actor, SpotFacts facts) =>
        facts.HeldBookingId == actor.ActiveBookingId ? null : facts.HeldBookingId;

    /// <summary>Назначенная бронь места списком из одного элемента или пустым списком.</summary>
    public IReadOnlyList<Guid> AssignedBookingOf(SpotFacts facts) =>
        facts.AssignedBookingId is { } bookingId ? [bookingId] : [];

    /// <summary>Кто занимает место (статус Occupied или Questioned, в том числе закрытое без освобождения), иначе <c>null</c>.</summary>
    public Guid? OccupantOf(SpotFacts facts) =>
        facts.Spot.Status is SpotStatus.Occupied or SpotStatus.Questioned ? facts.Spot.OccupantUserId : null;
}
