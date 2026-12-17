using ParkMark.BusinessLogic.Offline;
using ParkMark.DataAccess;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Офлайн-конфликт со всем, что о нём известно.</summary>
/// <param name="Entry">Запись истории OfflineConflictDetected — сам конфликт.</param>
/// <param name="Event">Исходное офлайн-действие.</param>
/// <param name="Author">Автор действия или <see langword="null"/>, если его больше нет.</param>
/// <param name="Resolution">Запись OfflineConflictResolved или <see langword="null"/>, пока конфликт открыт.</param>
/// <param name="ResolvedBy">Администратор, разрешивший конфликт; у автоматического разрешения — <see langword="null"/>.</param>
internal sealed record ConflictRecord(
    HistoryEntry Entry,
    OccupancyEvent Event,
    User? Author,
    HistoryEntry? Resolution,
    User? ResolvedBy);

/// <summary>
/// Чтение офлайн-конфликтов. Конфликт — запись истории OfflineConflictDetected; он открыт, пока нет записи
/// OfflineConflictResolved, которая на него ссылается. Общий шаг слоя: им пользуются разбор конфликтов и перепроверка.
/// </summary>
internal sealed class OfflineConflictReader(
    IHistoryRepository history,
    IOccupancyEventRepository events,
    IUserRepository users,
    ParkingCalendar calendar)
{
    /// <summary>Конфликт по записи истории или <see langword="null"/>, если записи нет или она не о конфликте.</summary>
    public async Task<ConflictRecord?> GetAsync(Guid historyId, CancellationToken ct)
    {
        var entry = await history.GetByIdAsync(historyId, ct);
        return entry is { ActionType: HistoryActionType.OfflineConflictDetected }
            ? await ToRecordAsync(entry, ct)
            : null;
    }

    /// <summary>
    /// Страница конфликтов, новые первыми: <paramref name="open"/> — только открытые или только разрешённые;
    /// <see langword="null"/> — все. Испорченный курсор — <see cref="ArgumentException"/> с параметром <c>cursor</c>.
    /// </summary>
    public async Task<RepositoryPage<ConflictRecord>> ListAsync(bool? open, string? cursor, int limit, CancellationToken ct)
    {
        var page = await history.GetConflictsAsync(open, cursor, limit, ct);
        var records = new List<ConflictRecord>(page.Items.Count);
        foreach (var entry in page.Items)
            records.Add(await ToRecordAsync(entry, ct));
        return new RepositoryPage<ConflictRecord>(records, page.NextCursor);
    }

    /// <summary>
    /// Открытые конфликты места, зарегистрированные в парковочный день <paramref name="day"/>, в порядке регистрации.
    /// </summary>
    public async Task<IReadOnlyList<OfflineConflictFacts>> GetOpenBySpotAsync(
        Parking parking,
        Guid spotId,
        DateOnly day,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parking);

        var dayStart = calendar.MidnightUtc(parking, day.AddDays(-1));
        var entries = await history.GetOpenConflictsBySpotAsync(spotId, dayStart, ct);
        var facts = new List<OfflineConflictFacts>(entries.Count);
        foreach (var entry in entries)
            facts.Add(ToFacts(entry, await EventOfAsync(entry, ct), parking, isOpen: true));
        return facts;
    }

    /// <summary>Факты о конфликте для правил офлайн-действий; день регистрации — по часовому поясу парковки.</summary>
    public OfflineConflictFacts Facts(ConflictRecord record, Parking parking)
    {
        ArgumentNullException.ThrowIfNull(record);
        return ToFacts(record.Entry, record.Event, parking, record.Resolution is null);
    }

    private OfflineConflictFacts ToFacts(HistoryEntry entry, OccupancyEvent action, Parking parking, bool isOpen) =>
        new(action, entry.ParkingId, entry.Id, calendar.LocalDay(parking, entry.CreatedAt), isOpen);

    private async Task<ConflictRecord> ToRecordAsync(HistoryEntry entry, CancellationToken ct)
    {
        var action = await EventOfAsync(entry, ct);
        var author = action.UserId is { } authorId ? await users.GetByIdAsync(authorId, ct) : null;
        var resolution = await history.GetConflictResolutionAsync(entry.Id, ct);
        var resolvedBy = resolution?.InitiatorUserId is { } adminId ? await users.GetByIdAsync(adminId, ct) : null;
        return new ConflictRecord(entry, action, author, resolution, resolvedBy);
    }

    private async Task<OccupancyEvent> EventOfAsync(HistoryEntry entry, CancellationToken ct)
    {
        var eventId = entry.OccupancyDetails?.OccupancyEventId
            ?? throw new InvalidOperationException($"У конфликта {entry.Id} нет ссылки на офлайн-действие.");
        return await events.GetByIdAsync(eventId, ct)
            ?? throw new InvalidOperationException($"Офлайн-действия {eventId} конфликта {entry.Id} нет.");
    }
}
