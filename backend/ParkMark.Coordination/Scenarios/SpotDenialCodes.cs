using ParkMark.BusinessLogic.Parking;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Scenarios;

/// <summary>Переводит отказы правил места в коды отказа сценария.</summary>
internal static class SpotDenialCodes
{
    /// <summary>
    /// Код отказа ручного действия («Занял», «Освободить»). Правила называют одним отказом «место не во вместимости»;
    /// по месту он уточняется: закрытое — <c>spot_unavailable</c>, иначе <c>spot_not_free</c>.
    /// </summary>
    public static string ForManual(SpotRuleDenial denial, ParkingSpot spot)
    {
        ArgumentNullException.ThrowIfNull(spot);

        return denial switch
        {
            SpotRuleDenial.Unavailable when !spot.IsActive || spot.Status == SpotStatus.Unavailable =>
                CoordinationErrorCodes.SpotUnavailable,
            SpotRuleDenial.Unavailable => CoordinationErrorCodes.SpotNotFree,
            SpotRuleDenial.MissingTag => CoordinationErrorCodes.SpotNotAllowed,
            SpotRuleDenial.AlreadyOccupying => CoordinationErrorCodes.AlreadyOccupying,
            SpotRuleDenial.NotOwner => CoordinationErrorCodes.NotYourSpot,
            _ => throw new InvalidOperationException($"Отказ {denial} не бывает у ручного действия с местом.")
        };
    }

    /// <summary>
    /// Код отказа действия администратора: место не подходит получателю по меткам — <c>spot_not_allowed</c>; любой
    /// другой отказ (недопустимый переход, место не во вместимости, получатель уже занимает место) —
    /// <c>transition_not_allowed</c>.
    /// </summary>
    public static string ForAdmin(SpotRuleDenial denial) =>
        denial == SpotRuleDenial.MissingTag
            ? CoordinationErrorCodes.SpotNotAllowed
            : CoordinationErrorCodes.TransitionNotAllowed;
}
