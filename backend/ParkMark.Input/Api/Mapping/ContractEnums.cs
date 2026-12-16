using ParkMark.Input.Api.Contracts;
using ParkMark.Models;

namespace ParkMark.Input.Api.Mapping;

/// <summary>
/// Перевод перечислений модели в перечисления контракта и обратно — единственное место всех пар. Перечисления
/// контракта объявлены отдельно, чтобы новое или переименованное значение модели не попало в API незаметно.
/// Неизвестное значение — ошибка программиста.
/// </summary>
internal static class ContractEnums
{
    /// <summary>Роль модели → роль контракта.</summary>
    public static UserRoleDto ToContract(UserRole role) => role switch
    {
        UserRole.Employee => UserRoleDto.Employee,
        UserRole.Admin => UserRoleDto.Admin,
        _ => throw Unknown(role)
    };

    /// <summary>Роль контракта → роль модели.</summary>
    public static UserRole ToModel(UserRoleDto role) => role switch
    {
        UserRoleDto.Employee => UserRole.Employee,
        UserRoleDto.Admin => UserRole.Admin,
        _ => throw Unknown(role)
    };

    /// <summary>Метка модели → метка контракта.</summary>
    public static UserTagDto ToContract(UserTag tag) => tag switch
    {
        UserTag.Disability => UserTagDto.Disability,
        UserTag.ElectricVehicle => UserTagDto.ElectricVehicle,
        _ => throw Unknown(tag)
    };

    /// <summary>Метка контракта → метка модели.</summary>
    public static UserTag ToModel(UserTagDto tag) => tag switch
    {
        UserTagDto.Disability => UserTag.Disability,
        UserTagDto.ElectricVehicle => UserTag.ElectricVehicle,
        _ => throw Unknown(tag)
    };

    private static ArgumentOutOfRangeException Unknown<T>(T value) where T : struct, Enum =>
        new(nameof(value), value, $"У значения {typeof(T).Name}.{value} нет пары в контракте.");
}
