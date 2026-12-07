using ParkMark.Models;

namespace ParkMark.BusinessLogic.Parking;

/// <summary>Итог проверки вопроса перед ответом владельца.</summary>
internal enum QuestionCheck
{
    /// <summary>Ответ относится к актуальному вопросу и дан его адресатом.</summary>
    Valid,

    /// <summary>Занятие сменилось или вопрос уже закрыт: ответ ничего не меняет.</summary>
    Stale,

    /// <summary>Отвечает не владелец из вопроса.</summary>
    NotOwner,

    /// <summary>Ответ не на тот вопрос: вид вопроса не подходит ответу.</summary>
    WrongTarget
}

/// <summary>
/// Единое правило проверки ночного вопроса и вопроса администратора: вид, место, владелец и версия занятия
/// (<see cref="Models.Entity.ParkingSpot.OccupiedAt"/>).
/// </summary>
internal sealed class OccupancyQuestionRules(SpotEligibilityRules eligibility)
{
    /// <summary>
    /// Сверяет вопрос с ответом и местом: сначала вид, затем отвечающего, затем само занятие. Ночной вопрос актуален,
    /// пока то же занятие «под вопросом»; вопрос администратора — пока то же занятие на месте. Вопрос о другом месте —
    /// <see cref="ArgumentException"/>.
    /// </summary>
    public QuestionCheck Check(SpotFacts facts, OccupancyQuestion request, Guid userId, OccupancyQuestionKind kind)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(request);
        if (userId == Guid.Empty)
            throw new ArgumentException("Нужен отвечающий пользователь.", nameof(userId));
        if (request.SpotId != facts.Spot.Id)
            throw new ArgumentException("Вопрос относится к другому месту.", nameof(request));

        if (request.Kind != kind)
            return QuestionCheck.WrongTarget;
        if (userId != request.OwnerId)
            return QuestionCheck.NotOwner;

        var spot = facts.Spot;
        var sameOccupancy = eligibility.OccupantOf(facts) == request.OwnerId
            && spot.OccupiedAt == request.ExpectedOccupancyVersion;
        var awaitsAnswer = kind == OccupancyQuestionKind.AdminRelease || spot.Status == SpotStatus.Questioned;
        return sameOccupancy && awaitsAnswer ? QuestionCheck.Valid : QuestionCheck.Stale;
    }
}
