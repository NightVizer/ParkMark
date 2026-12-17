using ParkMark.BusinessLogic.Bookings;
using ParkMark.BusinessLogic.Parking;
using ParkMark.BusinessLogic.Tests.Access;
using ParkMark.BusinessLogic.Tests.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Tests.Bookings;

/// <summary>Создаёт брони и снимки парковки для тестов публичными конструкторами и методами моделей.</summary>
internal static class TestBookings
{
    /// <summary>Местный день парковки в тестах; парковка живёт по UTC.</summary>
    public static readonly DateOnly Day = new(2026, 12, 7);

    /// <summary>Полночь парковки в конце тестового дня.</summary>
    public static readonly DateTimeOffset Midnight = new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Текущий момент по умолчанию; время задаётся явно, без системных часов.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Время создания броней теста по умолчанию: за час до <see cref="Now"/>.</summary>
    public static readonly DateTimeOffset CreatedAt = Now.AddHours(-1);

    /// <summary>
    /// Момент для изменяющих методов модели при подготовке брони: модель не принимает действие раньше создания брони,
    /// поэтому подготовка берёт момент заведомо позже; правила его не видят.
    /// </summary>
    private static readonly DateTimeOffset ModelSetupAt = DateTimeOffset.MaxValue;

    /// <summary>Сотрудник без меток.</summary>
    public static User Employee(params UserTag[] tags) => TestUsers.Create(UserRole.Employee, tags);

    /// <summary>Бронь сотрудника, ожидающая прибытия, без закрепления (виртуальная).</summary>
    public static Booking Waiting(User owner, DateTimeOffset? createdAt = null) =>
        new(owner.Id, TestSpots.ParkingId, createdAt ?? CreatedAt);

    /// <summary>Бронь сотрудника, которой предложено продление.</summary>
    public static Booking Offered(User owner)
    {
        var booking = Waiting(owner);
        booking.OfferExtension();
        return booking;
    }

    /// <summary>Бронь сотрудника, которую уже продлили.</summary>
    public static Booking Extended(User owner)
    {
        var booking = Offered(owner);
        booking.Extend();
        return booking;
    }

    /// <summary>Назначенная бронь: сотрудник приехал и получил место <paramref name="spotId"/>.</summary>
    public static Booking Assigned(User owner, Guid spotId)
    {
        var booking = Waiting(owner);
        booking.AssignOnArrival(spotId, ModelSetupAt);
        return booking;
    }

    /// <summary>Завершённая бронь: сотрудник приехал на место <paramref name="spotId"/>, затем место освободили.</summary>
    public static Booking Completed(User owner, Guid spotId)
    {
        var booking = Assigned(owner, spotId);
        booking.Complete(ModelSetupAt);
        return booking;
    }

    /// <summary>Бронь, которая уже не ожидает прибытия и окончилась с указанным статусом.</summary>
    public static Booking Ended(User owner, BookingStatus status)
    {
        var booking = Waiting(owner);
        switch (status)
        {
            case BookingStatus.Completed:
                booking.AssignOnArrival(Guid.NewGuid(), ModelSetupAt);
                booking.Complete(ModelSetupAt);
                break;
            case BookingStatus.Cancelled:
                booking.Cancel(BookingEndReason.UserRequested, ModelSetupAt);
                break;
            case BookingStatus.Expired:
                booking.Expire(ModelSetupAt);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "Нужен статус окончившейся брони.");
        }

        return booking;
    }

    /// <summary>Бронь сотрудника со скрытым закреплением места; факты места знают об этом закреплении.</summary>
    public static (Booking Booking, SpotFacts Spot) Held(User owner, string number = "H1", params SpotTag[] tags)
    {
        var booking = Waiting(owner);
        var spot = TestSpots.HeldBy(booking.Id, number, tags);
        booking.HoldSpot(spot.Spot.Id);
        return (booking, spot);
    }

    /// <summary>Чужая бронь со скрытым закреплением места и факты этого места.</summary>
    public static (WaitingBooking Waiting, SpotFacts Spot) OtherHeld(string number = "O1", params SpotTag[] tags)
    {
        var owner = Employee();
        var (booking, spot) = Held(owner, number, tags);
        return (new WaitingBooking(booking, owner), spot);
    }

    /// <summary>
    /// Ожидающая бронь со скрытым закреплением места, которое строит <paramref name="spotFor"/> по идентификатору
    /// брони: так место может быть уже занятым или закрытым, а закрепление ещё не снятым.
    /// </summary>
    public static (WaitingBooking Waiting, SpotFacts Spot) HeldOn(User owner, Func<Guid, SpotFacts> spotFor) =>
        HoldOn(VirtualOf(owner), spotFor);

    /// <summary>Закрепляет виртуальную бронь за местом, которое строит <paramref name="spotFor"/> по её идентификатору.</summary>
    public static (WaitingBooking Waiting, SpotFacts Spot) HoldOn(WaitingBooking waiting, Func<Guid, SpotFacts> spotFor)
    {
        var spot = spotFor(waiting.Booking.Id);
        waiting.Booking.HoldSpot(spot.Spot.Id);
        return (waiting, spot);
    }

    /// <summary>Виртуальная бронь сотрудника вместе с владельцем.</summary>
    public static WaitingBooking VirtualOf(User owner) => new(Waiting(owner), owner);

    /// <summary>
    /// Виртуальная бронь, созданная на секунду позже <paramref name="earlier"/>, но с меньшим идентификатором: место
    /// в очереди такой брони определяет время создания, а не случайный порядок идентификаторов. Идентификатор модель
    /// выдаёт сама, поэтому помощник создаёт брони, пока не получит меньший.
    /// </summary>
    public static WaitingBooking VirtualAfter(WaitingBooking earlier, User owner)
    {
        var createdAt = earlier.Booking.CreatedAt.AddSeconds(1);
        while (true)
        {
            var booking = Waiting(owner, createdAt);
            if (booking.Id.CompareTo(earlier.Booking.Id) < 0)
                return new WaitingBooking(booking, owner);
        }
    }

    /// <summary>Чужие виртуальные брони, ожидающие прибытия.</summary>
    public static IReadOnlyList<WaitingBooking> OthersVirtual(int count) =>
        Enumerable.Range(0, count)
            .Select(_ =>
            {
                var owner = Employee();
                return new WaitingBooking(Waiting(owner), owner);
            })
            .ToList();

    /// <summary>Снимок тестовой парковки на тестовый день.</summary>
    public static BookingSnapshot Snapshot(IReadOnlyList<SpotFacts> spots, IReadOnlyList<WaitingBooking>? waiting = null) =>
        new(TestSpots.ParkingId, Day, Midnight, spots, waiting ?? []);
}
