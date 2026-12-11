using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>Вид вопроса владельцу занятия.</summary>
public enum OccupancyQuestionKind
{
    /// <summary>Ночной вопрос: владелец ещё на месте или уже уехал.</summary>
    Night,

    /// <summary>Вопрос администратора при освобождении с вопросом: переставит ли владелец машину.</summary>
    AdminRelease
}

/// <summary>
/// Открытый вопрос владельцу занятия; его собирает и хранит координация. Ответ касается только указанного владельца
/// и версии занятия. Версия занятия — момент занятия места (<see cref="ParkingSpot.OccupiedAt"/>) на снимке, когда
/// вопрос задан.
/// </summary>
public sealed class OccupancyQuestion
{
    /// <summary>Создаёт вопрос; для вопроса администратора нужны администратор и его действие, для ночного их нет.</summary>
    /// <param name="id">Идентификатор вопроса.</param>
    /// <param name="spotId">Место, о занятии которого спрашивают.</param>
    /// <param name="ownerId">Владелец занятия, которому адресован вопрос.</param>
    /// <param name="kind">Вид вопроса.</param>
    /// <param name="parkingDay">Парковочный день, в который задан вопрос.</param>
    /// <param name="expectedOccupancyVersion">Версия занятия — момент занятия места, когда задан вопрос.</param>
    /// <param name="adminId">Администратор, задавший вопрос; только для <see cref="OccupancyQuestionKind.AdminRelease"/>.</param>
    /// <param name="adminActionId">Исходное действие администратора; только для <see cref="OccupancyQuestionKind.AdminRelease"/>.</param>
    public OccupancyQuestion(
        Guid id,
        Guid spotId,
        Guid ownerId,
        OccupancyQuestionKind kind,
        DateOnly parkingDay,
        DateTimeOffset expectedOccupancyVersion,
        Guid? adminId = null,
        Guid? adminActionId = null)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор вопроса.", nameof(id));
        if (spotId == Guid.Empty)
            throw new ArgumentException("Нужен идентификатор места.", nameof(spotId));
        if (ownerId == Guid.Empty)
            throw new ArgumentException("Нужен владелец занятия.", nameof(ownerId));
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (kind == OccupancyQuestionKind.Night && (adminId is not null || adminActionId is not null))
            throw new ArgumentException("У ночного вопроса нет администратора и его действия.", nameof(adminId));
        if (kind == OccupancyQuestionKind.AdminRelease
            && (adminId is null || adminId == Guid.Empty || adminActionId is null || adminActionId == Guid.Empty))
            throw new ArgumentException("Вопросу администратора нужны администратор и его действие.", nameof(adminId));

        Id = id;
        SpotId = spotId;
        OwnerId = ownerId;
        Kind = kind;
        ParkingDay = parkingDay;
        ExpectedOccupancyVersion = expectedOccupancyVersion;
        AdminId = adminId;
        AdminActionId = adminActionId;
    }

    /// <summary>Идентификатор вопроса.</summary>
    public Guid Id { get; }

    /// <summary>Место, о занятии которого спрашивают.</summary>
    public Guid SpotId { get; }

    /// <summary>Владелец занятия, которому адресован вопрос; отвечать может только он.</summary>
    public Guid OwnerId { get; }

    /// <summary>Вид вопроса.</summary>
    public OccupancyQuestionKind Kind { get; }

    /// <summary>Парковочный день, в который задан вопрос.</summary>
    public DateOnly ParkingDay { get; }

    /// <summary>Версия занятия — момент занятия места, когда задан вопрос; при другой версии ответ ничего не меняет.</summary>
    public DateTimeOffset ExpectedOccupancyVersion { get; }

    /// <summary>Администратор, задавший вопрос; задан только для <see cref="OccupancyQuestionKind.AdminRelease"/>.</summary>
    public Guid? AdminId { get; }

    /// <summary>Исходное действие администратора; задано только для <see cref="OccupancyQuestionKind.AdminRelease"/>.</summary>
    public Guid? AdminActionId { get; }
}
