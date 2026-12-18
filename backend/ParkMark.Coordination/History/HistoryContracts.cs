using ParkMark.Coordination.Accounts;
using ParkMark.Models;

namespace ParkMark.Coordination.History;

/// <summary>Фильтры поиска по истории: всё необязательно.</summary>
/// <param name="From">Начало периода, включительно.</param>
/// <param name="To">Конец периода, не включительно.</param>
/// <param name="FloorId">Этаж: записи о местах этажа и о бронях, назначенных на место этого этажа.</param>
/// <param name="Search">Строка поиска по ФИО, ID сотрудника или номеру места; каждое слово должно найтись.</param>
/// <param name="Cursor">Курсор страницы из предыдущего ответа.</param>
/// <param name="Limit">Размер страницы: по умолчанию 20, больше 100 не отдаётся.</param>
public sealed record HistoryQuery(
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    Guid? FloorId = null,
    string? Search = null,
    string? Cursor = null,
    int? Limit = null);

/// <summary>Запись истории в поиске.</summary>
/// <param name="Id">Запись.</param>
/// <param name="CreatedAt">Время записи.</param>
/// <param name="ActionType">Действие.</param>
/// <param name="Status">Исход.</param>
/// <param name="DetailKind">Вид деталей: бронь, отметка о месте или действие администратора.</param>
/// <param name="Spot">
/// Место записи, статус — на момент ответа: у записи о месте — место из деталей, у записи о брони — назначенное место
/// брони; иначе <see langword="null"/>.
/// </param>
/// <param name="PreviousStatus">Статус до: имя значения <see cref="BookingStatus"/> или <see cref="SpotStatus"/>.</param>
/// <param name="NewStatus">Статус после: имя значения <see cref="BookingStatus"/> или <see cref="SpotStatus"/>.</param>
/// <param name="Initiator">Инициатор; у системной и обезличенной записи — <see langword="null"/>.</param>
/// <param name="Reason">Причина действия администратора или его решения по конфликту.</param>
public sealed record HistoryItemView(
    Guid Id,
    DateTimeOffset CreatedAt,
    HistoryActionType ActionType,
    HistoryStatus Status,
    HistoryDetailKind DetailKind,
    SpotRefView? Spot,
    string? PreviousStatus,
    string? NewStatus,
    UserSummaryView? Initiator,
    string? Reason);

/// <summary>Детали записи истории.</summary>
/// <param name="Item">Запись, как в поиске.</param>
/// <param name="AffectedUser">
/// Затронутый сотрудник по виду деталей: у действия администратора — прежний владелец места, у назначения — получатель;
/// у брони — её владелец, у отказа без брони — отказанный сотрудник; у отметки о месте — её автор, без отметки —
/// инициатор.
/// </param>
/// <param name="BookingId">Бронь.</param>
/// <param name="RefusalReasonCode">Код отказа в создании брони.</param>
/// <param name="OccupancyEventId">Отметка «Занял» или «Освободить», в том числе офлайн-действие.</param>
/// <param name="ResolvesHistoryId">Запись о конфликте, который разрешает эта запись.</param>
/// <param name="Anonymized">Запись старше срока хранения показана обезличенной копией: поля личности пусты.</param>
public sealed record HistoryDetailsView(
    HistoryItemView Item,
    UserSummaryView? AffectedUser,
    Guid? BookingId,
    string? RefusalReasonCode,
    Guid? OccupancyEventId,
    Guid? ResolvesHistoryId,
    bool Anonymized);

/// <summary>Окно отчёта [From, To) и интервал отчёта в минутах (по умолчанию 60; для отчёта по запросам не нужен).</summary>
public sealed record AnalyticsRange(DateTimeOffset From, DateTimeOffset To, int? BucketMinutes = null)
{
    /// <summary>
    /// Наибольшее число интервалов в окне отчёта о загрузке. Больше — <c>validation_failed</c> с полем
    /// <see cref="BucketField"/> до чтения истории: срезы строятся в памяти на каждый интервал и этаж.
    /// </summary>
    public const int MaxBuckets = 10_000;

    /// <summary>Параметр запроса с интервалом отчёта — имя в контракте.</summary>
    public const string BucketField = "bucketMinutes";
}

/// <summary>Отчёт о загрузке по этажам.</summary>
public sealed record OccupancyAnalyticsView(IReadOnlyList<FloorLoadView> Floors);

/// <summary>Загрузка этажа по интервалам отчёта.</summary>
public sealed record FloorLoadView(Guid FloorId, string Number, IReadOnlyList<LoadBucketView> Buckets);

/// <summary>Загрузка на начало интервала: занятые места (включая «под вопросом») и доступные (входящие во вместимость).</summary>
public sealed record LoadBucketView(DateTimeOffset Start, int Occupied, int Available);

/// <summary>Отчёт по запросам брони: принятые запросы и отказы «Мест нет», включая отказы без брони.</summary>
public sealed record RequestAnalyticsView(int Succeeded, int RefusedNoSpots);
