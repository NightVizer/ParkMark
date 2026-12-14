namespace ParkMark.Models.Entity;

/// <summary>
/// Вопрос администратора владельцу занятия при освобождении места с вопросом: переставит ли он машину. Ответ касается
/// только этого владельца и версии занятия — момента занятия места, когда задан вопрос. Вопрос закрывается ответом
/// владельца или сам, без ответа, когда занятие завершилось или сменилось.
/// </summary>
public class AdminQuestion
{
    public Guid Id { get; }

    public Guid SpotId { get; private set; }

    public Guid OwnerId { get; private set; }

    public Guid AdminId { get; private set; }

    /// <summary>Исходное действие администратора: из его идентификатора строятся ключи событий.</summary>
    public Guid AdminActionId { get; private set; }

    /// <summary>Запись истории AdminCorrection, которой задан вопрос; через неё с вопросом связано уведомление.</summary>
    public Guid HistoryId { get; private set; }

    public DateOnly ParkingDay { get; private set; }

    /// <summary>Версия занятия — момент занятия места, когда задан вопрос.</summary>
    public DateTimeOffset OccupancyVersion { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Ответ владельца: «уберу» — <see langword="true"/>, «нет» — <see langword="false"/>; закрыт без ответа — нет.</summary>
    public bool? Answer { get; private set; }

    private AdminQuestion(Guid id)
    {
        Id = id;
    }

    /// <summary>Создаёт открытый вопрос администратора владельцу о занятии места с версией <paramref name="occupancyVersion"/>.</summary>
    public AdminQuestion(
        Guid spotId,
        Guid ownerId,
        Guid adminId,
        Guid adminActionId,
        Guid historyId,
        DateOnly parkingDay,
        DateTimeOffset occupancyVersion,
        DateTimeOffset createdAt)
    {
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
        if (ownerId == Guid.Empty)
            throw new ArgumentException("Нужен владелец занятия.", nameof(ownerId));
        if (adminId == Guid.Empty)
            throw new ArgumentException("Нужен администратор.", nameof(adminId));
        if (adminActionId == Guid.Empty)
            throw new ArgumentException("Нужно действие администратора.", nameof(adminActionId));
        if (historyId == Guid.Empty)
            throw new ArgumentException("Нужна запись истории.", nameof(historyId));
        if (createdAt < occupancyVersion)
            throw new ArgumentOutOfRangeException(nameof(createdAt), "Вопрос не может предшествовать занятию места.");

        Id = Guid.NewGuid();
        SpotId = spotId;
        OwnerId = ownerId;
        AdminId = adminId;
        AdminActionId = adminActionId;
        HistoryId = historyId;
        ParkingDay = parkingDay;
        OccupancyVersion = occupancyVersion;
        CreatedAt = createdAt;
    }

    /// <summary>Вопрос ещё ждёт ответа.</summary>
    public bool IsOpen => ClosedAt is null;

    /// <summary>Вопрос задан о занятии владельца <paramref name="ownerId"/> с версией <paramref name="occupancyVersion"/>.</summary>
    public bool IsAbout(Guid? ownerId, DateTimeOffset? occupancyVersion) =>
        ownerId == OwnerId && occupancyVersion == OccupancyVersion;

    /// <summary>
    /// Закрывает вопрос ответом владельца или, при <paramref name="answer"/> = <see langword="null"/>, без ответа.
    /// Закрытый вопрос не меняется.
    /// </summary>
    public void Close(DateTimeOffset at, bool? answer)
    {
        if (!IsOpen)
            throw new InvalidOperationException("Вопрос уже закрыт.");
        if (at < CreatedAt)
            throw new ArgumentOutOfRangeException(nameof(at), "Вопрос не может закрыться раньше, чем задан.");

        ClosedAt = at;
        Answer = answer;
    }
}
