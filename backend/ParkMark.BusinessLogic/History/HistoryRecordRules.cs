using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.History;

/// <summary>
/// Реализует <see cref="IHistoryRecordRules"/>. Сначала значимость (сейчас значимы все действия с любым исходом),
/// затем согласованность деталей: ровно один набор нужного вида, принадлежащий этой записи; вид подходит к действию
/// (как в инвариантах <see cref="HistoryEntry"/>, чтобы координация не получила «записывай» для записи,
/// которую нельзя собрать); код отказа у отклонённого создания брони; ссылка на конфликт — только и обязательно
/// у разрешения конфликта, которое записывается только с деталями офлайн-события.
/// </summary>
internal sealed class HistoryRecordRules : IHistoryRecordRules
{
    /// <inheritdoc />
    public HistoryRecordDecision Record(HistoryFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);

        if (!IsSignificant(facts.Action, facts.Status))
            return HistoryRecordDecision.Skip(facts.ParkingId);

        if (!ValidateDetails(facts))
            return HistoryRecordDecision.InvalidFacts(facts.ParkingId);

        return HistoryRecordDecision.Record(facts.EntryId, facts.ParkingId);
    }

    /// <summary>
    /// Значимы создание и исходы брони, отказы, назначение, занятие, освобождение, ночная проверка,
    /// действия администратора, конфликты и их разрешение — то есть все действия истории (решение пользователя 2026-12-07).
    /// </summary>
    private static bool IsSignificant(HistoryActionType action, HistoryStatus status) => true;

    /// <summary>Проверяет правила истории, по которым детали согласованы с событием.</summary>
    private static bool ValidateDetails(HistoryFacts facts)
    {
        return HasSingleDetailsOfDeclaredKind(facts)
            && DetailsBelongToEntry(facts)
            && DetailKindMatchesAction(facts.Action, facts.DetailKind)
            && HasRefusalCodeIfBookingRequestRejected(facts)
            && HasConflictLinkOnlyForResolution(facts);
    }

    /// <summary>Передан ровно один набор деталей, и он того вида, который заявлен.</summary>
    private static bool HasSingleDetailsOfDeclaredKind(HistoryFacts facts) =>
        (facts.Booking, facts.Occupancy, facts.Admin) switch
        {
            ({ }, null, null) => facts.DetailKind == HistoryDetailKind.Booking,
            (null, { }, null) => facts.DetailKind == HistoryDetailKind.OccupancyEvent,
            (null, null, { }) => facts.DetailKind == HistoryDetailKind.AdminAction,
            _ => false
        };

    /// <summary>Детали ссылаются на эту запись истории.</summary>
    private static bool DetailsBelongToEntry(HistoryFacts facts)
    {
        var historyId = facts.Booking?.HistoryId ?? facts.Occupancy?.HistoryId ?? facts.Admin?.HistoryId;
        return historyId == facts.EntryId;
    }

    /// <summary>Вид деталей допустим для действия; таблица повторяет инварианты <see cref="HistoryEntry"/>.</summary>
    private static bool DetailKindMatchesAction(HistoryActionType action, HistoryDetailKind kind) => action switch
    {
        HistoryActionType.BookingCreated or HistoryActionType.BookingExtensionOffered or
        HistoryActionType.BookingExtended or HistoryActionType.BookingAssigned or
        HistoryActionType.BookingCancelled or HistoryActionType.BookingExpired or
        HistoryActionType.BookingCompleted => kind == HistoryDetailKind.Booking,
        HistoryActionType.NightQuestioned or HistoryActionType.NightConfirmed or
        HistoryActionType.OfflineConflictDetected => kind == HistoryDetailKind.OccupancyEvent,
        HistoryActionType.SpotOccupied or HistoryActionType.SpotReleased =>
            kind is HistoryDetailKind.OccupancyEvent or HistoryDetailKind.AdminAction,
        // Модель допускает и детали администратора, но в них нет ссылки на конфликт (решение пользователя 2026-12-07).
        HistoryActionType.OfflineConflictResolved => kind == HistoryDetailKind.OccupancyEvent,
        HistoryActionType.AdminCorrection => kind == HistoryDetailKind.AdminAction,
        _ => false
    };

    /// <summary>Отклонённый запрос на создание брони несёт код отказа: по нему аналитика считает отказы.</summary>
    private static bool HasRefusalCodeIfBookingRequestRejected(HistoryFacts facts) =>
        facts is not { Action: HistoryActionType.BookingCreated, Status: HistoryStatus.Rejected }
        || !string.IsNullOrWhiteSpace(facts.Booking?.RefusalReasonCode);

    /// <summary>Ссылка на запись о конфликте есть у разрешения конфликта и только у него.</summary>
    private static bool HasConflictLinkOnlyForResolution(HistoryFacts facts) =>
        facts.Occupancy is null
        || facts.Occupancy.ResolvesConflict() == (facts.Action == HistoryActionType.OfflineConflictResolved);
}
