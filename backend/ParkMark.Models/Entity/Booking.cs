namespace ParkMark.Models.Entity;

public class Booking
{
    public Guid Id { get; }

    public Guid? UserId { get; private set; }

    public Guid ParkingId { get; private set; }

    public Guid? HeldSpotId { get; private set; }

    public Guid? AssignedSpotId { get; private set; }

    public BookingStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? AssignedAt { get; private set; }

    public DateTimeOffset? ExitAt { get; private set; }

    public bool WasExtended { get; private set; }

    public BookingEndReason? EndReason { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    private Booking(Guid id)
    {
        Id = id;
    }

    /// <summary>Создаёт активную бронь пользователя на указанной парковке со временем создания — временем сценария.</summary>
    public Booking(Guid userId, Guid parkingId, DateTimeOffset createdAt)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор пользователя.", nameof(userId));
        if (parkingId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор парковки.", nameof(parkingId));

        Id = Guid.NewGuid();
        UserId = userId;
        ParkingId = parkingId;
        CreatedAt = createdAt;
        Status = BookingStatus.Active;
    }

    /// <summary>Закрепляет место за бронью, пока она ожидает прибытия.</summary>
    public void HoldSpot(Guid spotId)
    {
        EnsureSpotId(spotId);
        if (!IsPendingArrival)
            throw new InvalidOperationException("Предварительно закрепить место можно только до прибытия.");

        HeldSpotId = spotId;
    }

    /// <summary>
    /// Снимает скрытое закрепление ожидающей брони без смены статуса: бронь уходит в виртуальную очередь, время
    /// создания и стадия ожидания сохраняются.
    /// </summary>
    public void ReleaseHold()
    {
        if (!IsPendingArrival)
            throw new InvalidOperationException("Снять закрепление можно только до прибытия.");

        HeldSpotId = null;
    }

    /// <summary>Возвращает идентификатор закреплённого места или <c>null</c>, если место не закреплено.</summary>
    public Guid? GetHeldSpotId() => HeldSpotId;

    /// <summary>Переводит активную бронь в ожидание ответа на предложение о продлении.</summary>
    public void OfferExtension()
    {
        if (Status != BookingStatus.Active || WasExtended)
            throw new InvalidOperationException("Продление можно предложить один раз для активной брони.");

        Status = BookingStatus.ExtensionOffered;
    }

    /// <summary>Принимает предложение о продлении и возвращает бронь в активное состояние.</summary>
    public void Extend()
    {
        if (Status != BookingStatus.ExtensionOffered)
            throw new InvalidOperationException("Бронь должна ожидать ответа на предложение о продлении.");

        WasExtended = true;
        Status = BookingStatus.Active;
    }

    /// <summary>При прибытии назначает закреплённое место или сохраняет уже сделанное назначение при повторном вызове.</summary>
    public void AssignOnArrival(DateTimeOffset at)
    {
        var spotId = HeldSpotId ?? AssignedSpotId
            ?? throw new InvalidOperationException("Для брони не закреплено место.");

        AssignOnArrival(spotId, at);
    }

    /// <summary>При прибытии записывает указанное место и время назначения и снимает предварительное закрепление.</summary>
    public void AssignOnArrival(Guid spotId, DateTimeOffset at)
    {
        EnsureSpotId(spotId);
        if ((Status is BookingStatus.Assigned or BookingStatus.Completed) && AssignedSpotId == spotId)
            return;
        if (!IsPendingArrival)
            throw new InvalidOperationException("Место можно назначить только для брони, ожидающей прибытия.");

        EnsureAtOrAfterCreation(at);
        AssignedSpotId = spotId;
        AssignedAt = at;
        HeldSpotId = null;
        Status = BookingStatus.Assigned;
    }

    /// <summary>Фиксирует выезд и завершает бронь с назначенным местом.</summary>
    public void Complete(DateTimeOffset at)
    {
        if (Status == BookingStatus.Completed)
            return;
        if (Status != BookingStatus.Assigned || AssignedAt is not { } assignedAt)
            throw new InvalidOperationException("Зафиксировать выезд можно для брони с назначенным местом.");
        if (at < assignedAt)
            throw new ArgumentOutOfRangeException(nameof(at), "Выезд не может предшествовать назначению места.");

        ExitAt = at;
        EndedAt = at;
        Status = BookingStatus.Completed;
    }

    /// <summary>Отменяет бронь, ожидающую прибытия, сохраняет причину и снимает закрепление места.</summary>
    public void Cancel(BookingEndReason reason, DateTimeOffset at)
    {
        if (!IsPendingArrival)
            return;
        if (!Enum.IsDefined(reason))
            throw new ArgumentOutOfRangeException(nameof(reason));

        EnsureAtOrAfterCreation(at);
        EndReason = reason;
        EndedAt = at;
        HeldSpotId = null;
        Status = BookingStatus.Cancelled;
    }

    /// <summary>Отмечает ожидающую прибытия бронь как истёкшую и снимает закрепление места.</summary>
    public void Expire(DateTimeOffset at)
    {
        if (!IsPendingArrival)
            return;

        EnsureAtOrAfterCreation(at);
        EndedAt = at;
        HeldSpotId = null;
        Status = BookingStatus.Expired;
    }

    public bool IsPendingArrival => Status is BookingStatus.Active or BookingStatus.ExtensionOffered;

    /// <summary>Отклоняет пустой идентификатор парковочного места.</summary>
    private static void EnsureSpotId(Guid spotId)
    {
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
    }

    /// <summary>Отклоняет время действия, если оно предшествует созданию брони.</summary>
    private void EnsureAtOrAfterCreation(DateTimeOffset at)
    {
        if (at < CreatedAt)
            throw new ArgumentOutOfRangeException(nameof(at), "Время действия не может предшествовать созданию брони.");
    }
}
