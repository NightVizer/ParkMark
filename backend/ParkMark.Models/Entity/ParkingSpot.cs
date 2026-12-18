namespace ParkMark.Models.Entity;

public class ParkingSpot
{
    public Guid Id { get; }

    public Guid FloorId { get; private set; }

    public string Number { get; private set; }

    public bool IsActive { get; private set; }

    private readonly List<SpotTag> _spotTags;

    /// <summary>Предоставляет метки парковочного места для чтения.</summary>
    public IReadOnlyCollection<SpotTag> SpotTags => _spotTags.AsReadOnly();

    public SpotStatus Status { get; private set; }

    public Guid? OccupantUserId { get; private set; }

    public DateTimeOffset? OccupiedAt { get; private set; }

    public DateTimeOffset? QuestionedAt { get; private set; }

    public DateTimeOffset? NightConfirmedAt { get; private set; }

    /// <summary>
    /// Время создания места. У мест, созданных до появления этого времени, — <see langword="null"/>: отчёт о загрузке
    /// считает такое место существующим всегда.
    /// </summary>
    public DateTimeOffset? CreatedAt { get; private set; }

    private ParkingSpot(Guid id, string number)
    {
        Id = id;
        Number = number;
        _spotTags = [];
    }

    /// <summary>
    /// Создаёт парковочное место с номером, набором меток, допустимым начальным статусом и временем создания
    /// <paramref name="createdAt"/> (без него место ведёт себя как место старых данных).
    /// </summary>
    public ParkingSpot(
        string number,
        IEnumerable<SpotTag>? spotTags = null,
        SpotStatus initialStatus = SpotStatus.Free,
        DateTimeOffset? createdAt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        if (initialStatus is not (SpotStatus.Free or SpotStatus.Unavailable or SpotStatus.Mutual))
            throw new ArgumentOutOfRangeException(nameof(initialStatus), "Нельзя создать место в занятом состоянии.");

        _spotTags = spotTags?.Distinct().ToList() ?? [];
        if (_spotTags.Any(tag => !Enum.IsDefined(tag)))
            throw new ArgumentException("Набор содержит неизвестный тег места.", nameof(spotTags));

        Id = Guid.NewGuid();
        Number = number;
        Status = initialStatus;
        IsActive = initialStatus != SpotStatus.Unavailable;
        CreatedAt = createdAt;
    }

    /// <summary>Проверяет, активно ли место, свободно ли оно и допускают ли метки пользователя его занятие.</summary>
    public bool IsAvailableFor(IReadOnlyCollection<UserTag> userTags)
    {
        ArgumentNullException.ThrowIfNull(userTags);

        return IsActive && Status == SpotStatus.Free
            && (!_spotTags.Contains(SpotTag.Invalid) || userTags.Contains(UserTag.Disability));
    }

    /// <summary>Проверяет доступность, затем записывает пользователя и время занятия места.</summary>
    public void Occupy(Guid userId, DateTimeOffset at, IReadOnlyCollection<UserTag> userTags)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор пользователя.", nameof(userId));
        if (!IsAvailableFor(userTags))
            throw new InvalidOperationException("Место недоступно для занятия.");

        OccupantUserId = userId;
        OccupiedAt = at;
        Status = SpotStatus.Occupied;
    }

    /// <summary>Освобождает место по запросу занимающего его пользователя и очищает данные занятия.</summary>
    public void Release(Guid userId, DateTimeOffset at)
    {
        if (Status is not (SpotStatus.Occupied or SpotStatus.Questioned) || OccupantUserId != userId)
            throw new InvalidOperationException("Место может освободить занимающий его пользователь.");

        EnsureAtOrAfterOccupancy(at);
        OccupantUserId = null;
        OccupiedAt = null;
        QuestionedAt = null;
        NightConfirmedAt = null;
        Status = IsActive ? SpotStatus.Free : SpotStatus.Unavailable;
    }

    /// <summary>
    /// Переводит занятое место в ожидание подтверждения и фиксирует время запроса. Время обновляется каждую ночь, в
    /// том числе когда место осталось «под вопросом» с прошлой ночи: по нему повтор той же полуночи не спрашивает снова.
    /// </summary>
    public void MarkQuestioned(DateTimeOffset at)
    {
        if (Status is not (SpotStatus.Occupied or SpotStatus.Questioned))
            throw new InvalidOperationException("Запрос можно отправить для занятого места.");

        EnsureAtOrAfterOccupancy(at);
        QuestionedAt = at;
        Status = SpotStatus.Questioned;
    }

    /// <summary>Подтверждает занятие после запроса и наступления следующих суток по часовому поясу парковки.</summary>
    public void ConfirmNight(DateTimeOffset now, Parking parking)
    {
        ArgumentNullException.ThrowIfNull(parking);
        if (Status != SpotStatus.Questioned)
            throw new InvalidOperationException("Место не ожидает подтверждения.");

        var occupiedAt = EnsureAtOrAfterOccupancy(now);
        if (QuestionedAt is { } questionedAt && now < questionedAt)
            throw new ArgumentOutOfRangeException(nameof(now), "Подтверждение не может предшествовать ночному запросу.");
        if (parking.GetLocalDay(now) <= parking.GetLocalDay(NightConfirmedAt ?? occupiedAt))
            throw new InvalidOperationException("Продлить занятие можно после наступления следующих суток на парковке.");

        NightConfirmedAt = now;
        QuestionedAt = null;
        Status = SpotStatus.Occupied;
    }

    /// <summary>Меняет признак активности и переводит свободное или недоступное место в соответствующий статус.</summary>
    public void SetActive(bool active)
    {
        IsActive = active;
        if (Status is SpotStatus.Free or SpotStatus.Unavailable)
            Status = active ? SpotStatus.Free : SpotStatus.Unavailable;
    }

    /// <summary>Проверяет и добавляет метку парковочного места.</summary>
    public void AddTag(SpotTag tag)
    {
        if (!Enum.IsDefined(tag))
            throw new ArgumentOutOfRangeException(nameof(tag));

        if (!_spotTags.Contains(tag))
            _spotTags.Add(tag);
    }

    /// <summary>Удаляет указанную метку парковочного места.</summary>
    public void RemoveTag(SpotTag tag) => _spotTags.Remove(tag);

    /// <summary>Проверяет, что действие произошло не раньше занятия, и возвращает время занятия места.</summary>
    private DateTimeOffset EnsureAtOrAfterOccupancy(DateTimeOffset at)
    {
        if (OccupiedAt is not { } occupiedAt || at < occupiedAt)
            throw new ArgumentOutOfRangeException(nameof(at), "Время действия не может предшествовать занятию места.");

        return occupiedAt;
    }

    /// <summary>Проверяет, свободно ли место от привязки к этажу или уже принадлежит указанному этажу.</summary>
    internal bool CanBelongToFloor(Guid floorId) => FloorId == Guid.Empty || FloorId == floorId;

    /// <summary>Привязывает место к этажу, если место не принадлежит другому этажу.</summary>
    internal void AssignToFloor(Guid floorId)
    {
        if (!CanBelongToFloor(floorId))
            throw new InvalidOperationException("Место уже принадлежит другому этажу.");

        FloorId = floorId;
    }
}
