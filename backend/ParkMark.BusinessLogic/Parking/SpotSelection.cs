namespace ParkMark.BusinessLogic.Parking;

/// <summary>Исход выбора места для брони.</summary>
public enum SpotSelectionOutcome
{
    /// <summary>Место выбрано.</summary>
    Selected,

    /// <summary>Подходящего места нет.</summary>
    NoCandidate
}

/// <summary>Решение о выборе места для брони; место задано только для <see cref="SpotSelectionOutcome.Selected"/>.</summary>
public sealed class SpotSelection
{
    private SpotSelection(SpotSelectionOutcome outcome, Guid? spotId)
    {
        Outcome = outcome;
        SpotId = spotId;
    }

    /// <summary>Исход выбора.</summary>
    public SpotSelectionOutcome Outcome { get; }

    /// <summary>Выбранное место; используется только на сервере до окончательного назначения.</summary>
    public Guid? SpotId { get; }

    /// <summary>Подходящего места нет.</summary>
    public static SpotSelection NoCandidate { get; } = new(SpotSelectionOutcome.NoCandidate, null);

    /// <summary>Выбрано указанное место.</summary>
    public static SpotSelection Selected(Guid spotId) => new(SpotSelectionOutcome.Selected, spotId);
}
