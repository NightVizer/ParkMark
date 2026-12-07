namespace ParkMark.BusinessLogic.Parking;

/// <summary>
/// Внешний контракт ночной проверки; потребитель — обработка задания полуночи парковки. Ответ владельца —
/// <see cref="IOccupancyReplyRules"/>.
/// </summary>
public interface INightCheckRules
{
    /// <summary>
    /// Помечает занятие «под вопросом» и адресует вопрос его владельцу. Проверяются занятия, которые были в местную
    /// полночь <paramref name="midnightUtc"/> и всё ещё актуальны, в том числе оставшиеся «под вопросом» с прошлой ночи
    /// (вопрос задаётся снова на новый парковочный день). Свободное место, занятие после полуночи и повторная проверка
    /// той же полуночи (место уже спрошено или подтверждено после неё) — <see cref="NightOccupancyOutcome.NoChange"/>.
    /// </summary>
    /// <param name="spot">Факты о месте на снимке задания.</param>
    /// <param name="day">Парковочный день, который начинается в эту полночь.</param>
    /// <param name="midnightUtc">Местная полночь парковки в UTC.</param>
    NightOccupancyDecision OpenNightCheck(SpotFacts spot, DateOnly day, DateTimeOffset midnightUtc);
}
