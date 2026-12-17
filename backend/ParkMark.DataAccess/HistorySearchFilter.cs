namespace ParkMark.DataAccess;

/// <summary>Фильтры поиска по истории парковки.</summary>
/// <param name="ParkingId">Парковка записей.</param>
/// <param name="AnonymizedUpTo">
/// Граница срока хранения: записи, созданные не позже неё, показываются обезличенными, поэтому ни по ФИО и ID
/// сотрудника, ни по брони (номер её места, этаж) не находятся — только по месту из деталей.
/// </param>
/// <param name="From">Начало периода, включительно.</param>
/// <param name="To">Конец периода, не включительно.</param>
/// <param name="FloorId">Этаж: место из деталей или назначенное место брони на этом этаже.</param>
/// <param name="Search">
/// Слова через пробел; каждое должно найтись без учёта регистра в ФИО или ID сотрудника, связанного с записью
/// (инициатор, затронутый действием администратора, владелец брони, автор отметки), либо в номере места записи.
/// </param>
public sealed record HistorySearchFilter(
    Guid ParkingId,
    DateTimeOffset AnonymizedUpTo,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    Guid? FloorId = null,
    string? Search = null);
