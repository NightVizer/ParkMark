using ParkMark.BusinessLogic.Parking;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>
/// Хранилище вопросов администратора владельцам занятий в транзакции вызывающего сценария. Для правил ответа вопрос
/// собирается в <see cref="OccupancyQuestion"/>. Ночной вопрос здесь не хранится: его выводит само место.
/// </summary>
internal sealed class OccupancyQuestionStore(IAdminQuestionRepository questions, ParkingCalendar calendar)
{
    /// <summary>
    /// Задаёт вопрос администратора <paramref name="adminId"/> владельцу занятия места <paramref name="spot"/>: версия
    /// занятия — момент занятия места, парковочный день — местный день сценария.
    /// </summary>
    public async Task<AdminQuestion> OpenAdminAsync(
        ScenarioScope scope,
        Parking parking,
        ParkingSpot spot,
        Guid adminId,
        Guid adminActionId,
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
            adminActionId,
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

    /// <summary>Вопрос администратора для правил ответа владельца.</summary>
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
            question.AdminActionId);
    }

    /// <summary>
    /// Закрывает без ответа открытый вопрос администратора о месте, если он задан о другом занятии: занятие
    /// завершилось или сменилось.
    /// </summary>
    public async Task CloseStaleAsync(ParkingSpot spot, DateTimeOffset at, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(spot);

        var open = await FindOpenAdminAsync(spot.Id, ct);
        if (open is not null && !open.IsAbout(ParkingSnapshot.OccupantOf(spot), spot.OccupiedAt))
            open.Close(at, answer: null);
    }
}
