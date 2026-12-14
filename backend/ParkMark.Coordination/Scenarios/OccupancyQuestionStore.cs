using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ParkMark.BusinessLogic.Parking;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Хранилище вопросов администратора владельцам занятий в транзакции вызывающего сценария. Для правил ответа вопрос
/// собирается в <see cref="OccupancyQuestion"/>. Ночной вопрос отдельно не хранится: его выводит само место «под
/// вопросом», а закрывает переход места (подтверждение или освобождение).
/// </summary>
internal sealed class OccupancyQuestionStore(IAdminQuestionRepository questions, ParkingCalendar calendar)
{
    /// <summary>Пространство имён UUID v5 ночных вопросов.</summary>
    private static readonly Guid NightQuestionNamespace = new("6f1c2a52-9b7e-4d0e-8a43-3c5d1e0b7f29");

    /// <summary>
    /// Открытый ночной вопрос места или <see langword="null"/>, если место не «под вопросом». Вопрос выводится из места:
    /// владелец — занимающий место, версия занятия — момент занятия, парковочный день — местный день вопроса.
    /// </summary>
    public OccupancyQuestion? FindOpenNight(ParkingSpot spot, Parking parking)
    {
        ArgumentNullException.ThrowIfNull(spot);
        ArgumentNullException.ThrowIfNull(parking);

        if (spot.Status != SpotStatus.Questioned
            || ParkingSnapshot.OccupantOf(spot) is not { } ownerId
            || spot.OccupiedAt is not { } occupiedAt
            || spot.QuestionedAt is not { } questionedAt)
            return null;

        return new OccupancyQuestion(
            NightQuestionId(spot.Id, occupiedAt),
            spot.Id,
            ownerId,
            OccupancyQuestionKind.Night,
            calendar.LocalDay(parking, questionedAt),
            occupiedAt);
    }

    /// <summary>
    /// Идентификатор ночного вопроса о занятии места: детерминированный UUID v5 места и версии занятия, одинаковый для
    /// всех ночей одного занятия.
    /// </summary>
    public static Guid NightQuestionId(Guid spotId, DateTimeOffset occupancyVersion)
    {
        var name = Encoding.UTF8.GetBytes(
            $"{spotId:N}:{occupancyVersion.UtcTicks.ToString(CultureInfo.InvariantCulture)}");
        var data = new byte[16 + name.Length];
        NightQuestionNamespace.TryWriteBytes(data, bigEndian: true, out _);
        name.CopyTo(data, 16);
        var hash = SHA1.HashData(data);
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash.AsSpan(0, 16), bigEndian: true);
    }

    /// <summary>
    /// Задаёт вопрос администратора <paramref name="adminId"/> владельцу занятия места <paramref name="spot"/> записью
    /// истории <paramref name="historyId"/>: версия занятия — момент занятия места, парковочный день — местный день
    /// сценария.
    /// </summary>
    public async Task<AdminQuestion> OpenAdminAsync(
        ScenarioScope scope,
        Parking parking,
        ParkingSpot spot,
        Guid adminId,
        Guid historyId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(spot);

        var ownerId = ParkingSnapshot.OccupantOf(spot)
            ?? throw new InvalidOperationException($"Место {spot.Id} не занято: спрашивать некого.");
        var question = new AdminQuestion(
            spot.Id,
            ownerId,
            adminId,
            historyId,
            calendar.LocalDay(parking, scope.Now),
            spot.OccupiedAt!.Value,
            scope.Now);
        await questions.AddAsync(question, ct);
        return question;
    }

    /// <summary>
    /// Открытый вопрос администратора о месте или <see langword="null"/>. Вопрос, закрытый этим же сценарием, но ещё не
    /// сохранённый, открытым не считается.
    /// </summary>
    public async Task<AdminQuestion?> FindOpenAdminAsync(Guid spotId, CancellationToken ct)
    {
        var question = await questions.GetOpenBySpotIdAsync(spotId, ct);
        return question is { IsOpen: true } ? question : null;
    }

    /// <summary>Открытый вопрос администратора о текущем занятии места или <see langword="null"/>.</summary>
    public async Task<AdminQuestion?> FindOpenAboutCurrentAsync(ParkingSpot spot, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(spot);

        var open = await FindOpenAdminAsync(spot.Id, ct);
        return open is not null && IsAboutCurrent(open, spot) ? open : null;
    }

    /// <summary>
    /// Вопрос администратора для правил ответа владельца. Действие администратора в БД не хранится (решение 24), поэтому
    /// исходным действием в вопросе правил служит запись AdminCorrection, которой задан вопрос.
    /// </summary>
    public static OccupancyQuestion ToRuleQuestion(AdminQuestion question)
    {
        ArgumentNullException.ThrowIfNull(question);
        return new OccupancyQuestion(
            question.Id,
            question.SpotId,
            question.OwnerId,
            OccupancyQuestionKind.AdminRelease,
            question.ParkingDay,
            question.OccupancyVersion,
            question.AdminId,
            adminActionId: question.HistoryId);
    }

    /// <summary>
    /// Закрывает без ответа открытый вопрос администратора о месте, если он задан о другом занятии: занятие
    /// завершилось или сменилось.
    /// </summary>
    public async Task CloseStaleAsync(ParkingSpot spot, DateTimeOffset at, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(spot);

        var open = await FindOpenAdminAsync(spot.Id, ct);
        if (open is not null && !IsAboutCurrent(open, spot))
            open.Close(at, answer: null);
    }

    private static bool IsAboutCurrent(AdminQuestion question, ParkingSpot spot) =>
        question.IsAbout(ParkingSnapshot.OccupantOf(spot), spot.OccupiedAt);
}
