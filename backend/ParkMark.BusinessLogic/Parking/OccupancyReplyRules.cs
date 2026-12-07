namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Реализует <see cref="IOccupancyReplyRules"/>. Вопрос проверяет <see cref="OccupancyQuestionRules"/>: устаревший —
/// «без изменений», чужой ответ или ответ не на тот вопрос — отказ. Остальные ночные вопросы того же занятия закрывает
/// координация.
/// </summary>
internal sealed class OccupancyReplyRules(OccupancyQuestionRules questions) : IOccupancyReplyRules
{
    /// <inheritdoc />
    public NightOccupancyDecision ResolveNightReply(SpotFacts spot, OccupancyQuestion request, Guid userId, bool stillHere)
    {
        var check = questions.Check(spot, request, userId, OccupancyQuestionKind.Night);
        var spotId = spot.Spot.Id;
        var day = request.ParkingDay;

        return check switch
        {
            QuestionCheck.Valid when stillHere => NightOccupancyDecision.Confirm(spotId, request.OwnerId, day),
            QuestionCheck.Valid => NightOccupancyDecision.Release(spotId, request.OwnerId, day),
            QuestionCheck.Stale => NightOccupancyDecision.NoChange(spotId, day),
            _ => NightOccupancyDecision.Denied(spotId, day, DenialOf(check))
        };
    }

    /// <inheritdoc />
    public AdminCorrectionDecision ResolveAdminReply(SpotFacts spot, OccupancyQuestion request, Guid userId, bool willMove)
    {
        var check = questions.Check(spot, request, userId, OccupancyQuestionKind.AdminRelease);
        var spotId = spot.Spot.Id;

        return check switch
        {
            // Вопрос администратора всегда несёт администратора: это проверяет OccupancyQuestion.
            QuestionCheck.Valid when willMove => AdminCorrectionDecision.OwnerWillMove(
                spotId, request.OwnerId, request.AdminId!.Value,
                spot.AssignedBookingId is { } bookingId ? [bookingId] : []),
            QuestionCheck.Valid => AdminCorrectionDecision.OwnerDeclined(spotId, request.AdminId!.Value),
            QuestionCheck.Stale => AdminCorrectionDecision.NoChange(spotId),
            _ => AdminCorrectionDecision.Denied([spotId], null, DenialOf(check))
        };
    }

    /// <summary>Причина отказа для непринятого ответа.</summary>
    private static SpotRuleDenial DenialOf(QuestionCheck check) => check switch
    {
        QuestionCheck.NotOwner => SpotRuleDenial.NotOwner,
        QuestionCheck.WrongTarget => SpotRuleDenial.WrongTarget,
        _ => throw new ArgumentOutOfRangeException(nameof(check))
    };
}
