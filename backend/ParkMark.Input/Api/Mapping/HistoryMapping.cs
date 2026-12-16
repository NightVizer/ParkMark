using ParkMark.Coordination.History;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Mapping;

/// <summary>История и аналитика: запросы → фильтры координации, представления → DTO.</summary>
internal static class HistoryMapping
{
    /// <summary>Запрос поиска → фильтры истории; все поля необязательны.</summary>
    public static HistoryQuery ToQuery(HistorySearchRequest request) =>
        new(request.From, request.To, request.FloorId, request.Search, request.Cursor, request.Limit);

    /// <summary>Параметры отчёта о загрузке → окно и интервал отчёта.</summary>
    public static AnalyticsRange ToRange(AnalyticsQuery query) => new(query.From, query.To, query.BucketMinutes);

    /// <summary>Границы отчёта по запросам брони → окно отчёта; интервал этому отчёту не нужен.</summary>
    public static AnalyticsRange ToRange(DateTimeOffset from, DateTimeOffset to) => new(from, to);

    /// <summary>Запись истории → запись контракта с перечислениями контракта.</summary>
    public static HistoryItemResponse ToResponse(HistoryItemView item) => new()
    {
        Id = item.Id,
        CreatedAt = item.CreatedAt,
        ActionType = ContractEnums.ToContract(item.ActionType),
        Status = ContractEnums.ToContract(item.Status),
        DetailKind = ContractEnums.ToContract(item.DetailKind),
        Spot = item.Spot is { } spot ? ParkingMapping.ToDto(spot) : null,
        PreviousStatus = item.PreviousStatus,
        NewStatus = item.NewStatus,
        Initiator = item.Initiator is { } initiator ? AccountMapping.ToResponse(initiator) : null,
        Reason = item.Reason
    };

    /// <summary>Подробности записи истории → ответ с затронутым сотрудником и ссылками.</summary>
    public static HistoryDetailsResponse ToResponse(HistoryDetailsView details) => new()
    {
        Item = ToResponse(details.Item),
        AffectedUser = details.AffectedUser is { } user ? AccountMapping.ToResponse(user) : null,
        BookingId = details.BookingId,
        RefusalReasonCode = details.RefusalReasonCode,
        OccupancyEventId = details.OccupancyEventId,
        ResolvesHistoryId = details.ResolvesHistoryId,
        Anonymized = details.Anonymized
    };

    /// <summary>Отчёт о загрузке → этажи с интервалами.</summary>
    public static OccupancyAnalyticsResponse ToResponse(OccupancyAnalyticsView report) => new()
    {
        Floors = report.Floors.Select(floor => new FloorLoadDto
        {
            FloorId = floor.FloorId,
            Number = floor.Number,
            Buckets = floor.Buckets
                .Select(bucket => new LoadBucketDto { Start = bucket.Start, Occupied = bucket.Occupied, Available = bucket.Available })
                .ToArray()
        }).ToArray()
    };

    /// <summary>Отчёт по запросам брони → принятые запросы и отказы «Мест нет».</summary>
    public static RequestAnalyticsResponse ToResponse(RequestAnalyticsView report) => new()
    {
        Succeeded = report.Succeeded,
        RefusedNoSpots = report.RefusedNoSpots
    };
}
