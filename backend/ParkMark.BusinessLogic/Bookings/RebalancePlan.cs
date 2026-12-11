namespace ParkMark.BusinessLogic.Bookings;

/// <summary>
/// План одного вызова перераспределения: решения в порядке добавления. Гарантирует один итог на бронь и что место
/// выдаётся не больше одной брони. Создаётся на один вызов и в контейнере не регистрируется.
/// </summary>
internal sealed class RebalancePlan
{
    private readonly List<BookingDecision> _decisions = [];
    private readonly HashSet<Guid> _decidedBookingIds = [];
    private readonly HashSet<Guid> _takenSpotIds = [];

    /// <summary>Фиксирует итог брони и выданное ей место; второй итог той же брони или повторная выдача места — ошибка.</summary>
    public void Add(BookingDecision decision)
    {
        var bookingId = decision.BookingId
            ?? throw new InvalidOperationException("Решение плана должно называть бронь.");
        if (_decidedBookingIds.Contains(bookingId))
            throw new InvalidOperationException("У брони уже есть итог в этом плане.");
        if (decision.SpotId is { } spotId && !_takenSpotIds.Add(spotId))
            throw new InvalidOperationException("Место уже выдано в этом плане.");

        _decidedBookingIds.Add(bookingId);
        _decisions.Add(decision);
    }

    /// <summary>У брони уже есть итог в этом плане.</summary>
    public bool HasDecision(Guid bookingId) => _decidedBookingIds.Contains(bookingId);

    /// <summary>Место уже выдано в этом плане.</summary>
    public bool IsTaken(Guid spotId) => _takenSpotIds.Contains(spotId);

    /// <summary>Итоги в порядке добавления.</summary>
    public IReadOnlyList<BookingDecision> ToList() => _decisions.ToList();
}
