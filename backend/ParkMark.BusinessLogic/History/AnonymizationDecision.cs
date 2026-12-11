using ParkMark.Models.Entity;

namespace ParkMark.BusinessLogic.History;

/// <summary>Исход решения об обезличивании записи истории.</summary>
public enum AnonymizationOutcome
{
    /// <summary>Срок хранения истёк; координация атомарно сохраняет обезличенную копию вместе с признаком выполнения.</summary>
    Anonymize,

    /// <summary>Срок хранения ещё не истёк; запись остаётся без изменений.</summary>
    NotDue
}

/// <summary>Решение об обезличивании записи истории; обезличенная копия задана только для <see cref="AnonymizationOutcome.Anonymize"/>.</summary>
public sealed class AnonymizationDecision
{
    private AnonymizationDecision(AnonymizationOutcome outcome, Guid entryId, HistoryEntry? anonymizedEntry)
    {
        Outcome = outcome;
        EntryId = entryId;
        AnonymizedEntry = anonymizedEntry;
    }

    /// <summary>Исход решения.</summary>
    public AnonymizationOutcome Outcome { get; }

    /// <summary>Идентификатор существующей записи истории.</summary>
    public Guid EntryId { get; }

    /// <summary>Обезличенная копия записи с тем же идентификатором; задана только для <see cref="AnonymizationOutcome.Anonymize"/>.</summary>
    public HistoryEntry? AnonymizedEntry { get; }

    /// <summary>Заменить запись указанной обезличенной копией.</summary>
    public static AnonymizationDecision Anonymize(HistoryEntry anonymizedEntry) =>
        new(AnonymizationOutcome.Anonymize, anonymizedEntry.Id, anonymizedEntry);

    /// <summary>Срок хранения записи ещё не истёк.</summary>
    public static AnonymizationDecision NotDue(Guid entryId) =>
        new(AnonymizationOutcome.NotDue, entryId, null);
}
