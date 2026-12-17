namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Состояние одного прохода сценария; создаёт <see cref="ScenarioRunner"/>. Повтор после отклонённой фиксации
/// получает новую область: накопленное прежним проходом отбрасывается.
/// </summary>
internal sealed class ScenarioScope(string operation, DateTimeOffset now)
{
    private readonly List<Guid> _changedSpotIds = [];
    private readonly List<PendingDelivery> _deliveries = [];
    private readonly List<Func<CancellationToken, Task>> _beforeCommit = [];
    private readonly List<Func<CancellationToken, Task>> _afterCommit = [];
    private readonly HashSet<string> _afterCommitKeys = new(StringComparer.Ordinal);
    private readonly HashSet<Guid> _suppressedConflicts = [];
    private readonly HashSet<Guid> _recheckedSpots = [];
    private readonly HashSet<(Guid RecipientId, string DedupKey)> _notificationKeys = [];
    private bool _dueDeadlinesApplied;

    /// <summary>Код операции сценария.</summary>
    public string Operation { get; } = operation;

    /// <summary>
    /// Идентификатор прохода сценария, новый на каждый проход: ключ событий, у которых нет собственного идентификатора,
    /// например «Освободить все».
    /// </summary>
    public Guid OperationId { get; } = Guid.NewGuid();

    /// <summary>Одно время на все записи сценария, взятое из управляемых часов.</summary>
    public DateTimeOffset Now { get; } = now;

    /// <summary>Отказ сценария фиксируется, а не откатывается: см. <see cref="KeepOnDenial"/>.</summary>
    public bool KeepsOnDenial { get; private set; }

    /// <summary>Места, изменённые сценарием, в порядке изменения; их получает сигнал «карта изменилась».</summary>
    public IReadOnlyCollection<Guid> ChangedSpotIds => _changedSpotIds;

    /// <summary>
    /// Уведомления, созданные сценарием, в порядке создания, с их страховочными заданиями повтора; по ним после
    /// фиксации уходит push.
    /// </summary>
    public IReadOnlyList<PendingDelivery> Deliveries => _deliveries;

    /// <summary>
    /// Действия в конце сценария, в его транзакции, перед фиксацией, в порядке регистрации; при откате не выполняются.
    /// </summary>
    public IReadOnlyList<Func<CancellationToken, Task>> BeforeCommitActions => _beforeCommit;

    /// <summary>Действия после успешной фиксации в порядке регистрации.</summary>
    public IReadOnlyList<Func<CancellationToken, Task>> AfterCommitActions => _afterCommit;

    /// <summary>
    /// Помечает отказ, исход которого правила требуют сохранить, например отзыв всех токенов при повторе заменённого
    /// refresh-токена: исполнитель фиксирует транзакцию и возвращает отказ.
    /// </summary>
    public void KeepOnDenial() => KeepsOnDenial = true;

    /// <summary>Отмечает место изменённым в этом сценарии.</summary>
    public void AddChangedSpot(Guid spotId)
    {
        if (!_changedSpotIds.Contains(spotId))
            _changedSpotIds.Add(spotId);
    }

    /// <summary>
    /// Исключает конфликт из перепроверки в этом сценарии: администратор разбирает его сам, и его исправление места
    /// не должно разрешить этот же конфликт автоматически.
    /// </summary>
    public void SuppressRecheck(Guid conflictHistoryId) => _suppressedConflicts.Add(conflictHistoryId);

    /// <summary>Конфликт исключён из перепроверки в этом сценарии.</summary>
    public bool IsRecheckSuppressed(Guid conflictHistoryId) => _suppressedConflicts.Contains(conflictHistoryId);

    /// <summary>
    /// Отмечает, что конфликты места перепроверяются в этом сценарии. <see langword="false"/> — место уже
    /// перепроверено: не больше одной перепроверки и одного разрешения на место за сценарий.
    /// </summary>
    public bool MarkRechecked(Guid spotId) => _recheckedSpots.Add(spotId);

    /// <summary>
    /// Отмечает ключ дедупликации уведомления получателю добавленным в этом сценарии. <see langword="false"/> — такое
    /// уведомление сценарий уже добавил: проверка по БД его ещё не видит, а повтор нарушил бы уникальность ключа при
    /// фиксации (Р4).
    /// </summary>
    public bool MarkNotificationKey(Guid recipientId, string dedupKey) =>
        _notificationKeys.Add((recipientId, dedupKey));

    /// <summary>
    /// Отмечает, что наступившие сроки ожидающих броней применены в этом сценарии. <see langword="false"/> — уже
    /// применены: время сценария одно, поэтому новых наступивших сроков после первого прохода нет.
    /// </summary>
    public bool MarkDueDeadlinesApplied()
    {
        if (_dueDeadlinesApplied)
            return false;
        _dueDeadlinesApplied = true;
        return true;
    }

    /// <summary>Отмечает уведомление созданным в этом сценарии вместе с его страховочным заданием повтора.</summary>
    public void AddNotification(Guid notificationId, Guid guardTriggerId) =>
        _deliveries.Add(new PendingDelivery(notificationId, guardTriggerId));

    /// <summary>
    /// Регистрирует действие на конец сценария, в его транзакции перед фиксацией: оно видит итог всех решений
    /// сценария. Действие, зарегистрированное во время этого шага, тоже выполнится.
    /// </summary>
    public void BeforeCommit(Func<CancellationToken, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _beforeCommit.Add(action);
    }

    /// <summary>Регистрирует действие, которое выполнится только после успешной фиксации.</summary>
    public void AfterCommit(Func<CancellationToken, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _afterCommit.Add(action);
    }

    /// <summary>
    /// Регистрирует действие после фиксации один раз на сценарий: повтор с тем же ключом игнорируется. Так уходит
    /// один сигнал карты, сколько бы мест ни изменил сценарий.
    /// </summary>
    public void AfterCommitOnce(string key, Func<CancellationToken, Task> action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (_afterCommitKeys.Add(key))
            AfterCommit(action);
    }
}

/// <summary>
/// Новое уведомление и его страховочное задание повтора доставки: первая отправка идёт по этому заданию, а если её итог
/// не записан, задание сработает само.
/// </summary>
internal sealed record PendingDelivery(Guid NotificationId, Guid GuardTriggerId);
