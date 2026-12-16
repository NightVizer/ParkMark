using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.History;

/// <summary>
/// Внешний контракт обезличивания записи истории после срока хранения. Правило есть, но пока нигде не запускается:
/// задания планировщика и вызывающего сценария нет сознательно. Уже обезличенные записи координация отсекает до вызова.
/// </summary>
public interface IHistoryRetentionRules
{
    /// <summary>Строит обезличенную копию записи, если срок хранения истёк к моменту <paramref name="now"/>.</summary>
    AnonymizationDecision Anonymize(HistoryEntry entry, DateTimeOffset now);

    /// <summary>
    /// Граница срока хранения к моменту <paramref name="now"/>: запись, созданная не позже неё, обезличивается
    /// (<see cref="Anonymize"/>), созданная позже — нет. По ней координация не ищет обезличенные записи по личности.
    /// </summary>
    DateTimeOffset AnonymizedUpTo(DateTimeOffset now);
}
