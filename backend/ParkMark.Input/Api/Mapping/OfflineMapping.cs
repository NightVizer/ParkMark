using ParkMark.Coordination.Offline;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Mapping;

/// <summary>
/// Офлайн-пакет и офлайн-конфликты: запросы → команды координации, представления → DTO. Код причины конфликта,
/// причина решения и ссылка на исправление в контракт не передаются.
/// </summary>
internal static class OfflineMapping
{
    /// <summary>Пакет офлайн-действий → команды в порядке пакета; упорядочивает по <c>sequence</c> координация.</summary>
    public static IReadOnlyList<OfflineEventCommand> ToCommands(OfflineSyncRequest request) =>
        request.Events
            .Select(item => new OfflineEventCommand(
                item.ClientEventId,
                item.Sequence,
                ContractEnums.ToModel(item.Action),
                item.SpotId,
                item.DeviceCreatedAt))
            .ToArray();

    /// <summary>Итог приёма пакета → исход каждого действия и время сервера.</summary>
    public static OfflineSyncResponse ToResponse(OfflineSyncView view) => new()
    {
        Results = view.Results
            .Select(result => new OfflineEventResultDto
            {
                ClientEventId = result.ClientEventId,
                Result = ContractEnums.ToContract(result.Result),
                ReasonCode = result.ReasonCode
            })
            .ToArray(),
        ServerTime = view.ServerTime
    };

    /// <summary>Параметры списка конфликтов → запрос страницы; без <c>state</c> — все конфликты.</summary>
    public static ConflictQuery ToQuery(ConflictListQuery query) =>
        new(query.State is { } state ? ContractEnums.ToModel(state) : null, query.Cursor, query.Limit);

    /// <summary>Решение администратора → команда; без <c>correction</c> — без исправления места.</summary>
    public static ResolveConflictCommand ToCommand(ResolveConflictRequest request) =>
        new(request.Reason, request.Correction is { } correction ? ContractEnums.ToModel(correction) : null);

    /// <summary>Офлайн-конфликт → конфликт контракта.</summary>
    public static ConflictResponse ToResponse(ConflictView conflict) => new()
    {
        HistoryId = conflict.HistoryId,
        CreatedAt = conflict.CreatedAt,
        Action = ContractEnums.ToContract(conflict.Action),
        Spot = ParkingMapping.ToDto(conflict.Spot),
        User = conflict.User is { } user ? AccountMapping.ToResponse(user) : null,
        Resolved = conflict.Resolved,
        Resolution = conflict.Resolution is { } resolution
            ? new ConflictResolutionDto
            {
                HistoryId = resolution.HistoryId,
                ResolvedAt = resolution.ResolvedAt,
                ResolvedBy = resolution.ResolvedBy is { } resolvedBy ? AccountMapping.ToResponse(resolvedBy) : null
            }
            : null
    };
}
