using System.Reflection;
using ParkMark.Input.Api.Mapping;
using ParkMark.Models;

namespace ParkMark.Input.Tests.Contract;

/// <summary>
/// Статическая проверка перечислений контракта: у каждого значения перечисления модели есть пара в контракте, у
/// каждого значения контракта — пара в модели, и перевод обратим. Новое значение модели не попадёт в API незаметно.
/// Исключение — значения только для показа, перечисленные в <see cref="ContractOnly"/>.
/// </summary>
public sealed class ContractEnumsTests
{
    /// <summary>
    /// Значения контракта без пары в модели: <c>Booked</c> — свободное место со скрытым закреплением, показанное на
    /// карте как забронированное (ADR 0003); в модели место остаётся <c>Free</c>.
    /// </summary>
    private static readonly HashSet<object> ContractOnly = [ParkMark.Input.Api.Contracts.SpotStatusDto.Booked];

    /// <summary>Пары «перечисление модели → перечисление контракта», объявленные в <see cref="ContractEnums"/>.</summary>
    public static TheoryData<Type, Type> Pairs()
    {
        var data = new TheoryData<Type, Type>();
        foreach (var method in ToContractMethods())
            data.Add(method.GetParameters()[0].ParameterType, method.ReturnType);
        return data;
    }

    /// <summary>
    /// Роль и метка пользователя, статус места, результат синхронизации, статус брони (своя бронь на карте), тип
    /// уведомления, тип действия, исход и вид записи истории, «Занял» / «Освободить» офлайн-действия и конфликта, исправление места и
    /// фильтр конфликтов переводятся в контракт.
    /// </summary>
    [Fact]
    public void ConnectedEnumsHaveContractPairs()
    {
        var models = ToContractMethods().Select(method => method.GetParameters()[0].ParameterType).ToArray();

        Assert.Contains(typeof(UserRole), models);
        Assert.Contains(typeof(UserTag), models);
        Assert.Contains(typeof(SpotStatus), models);
        Assert.Contains(typeof(SyncResult), models);
        Assert.Contains(typeof(BookingStatus), models);
        Assert.Contains(typeof(NotificationType), models);
        Assert.Contains(typeof(HistoryActionType), models);
        Assert.Contains(typeof(HistoryStatus), models);
        Assert.Contains(typeof(HistoryDetailKind), models);
        Assert.Contains(typeof(OccupancyStatus), models);
        Assert.Contains(typeof(AdminActionKind), models);
        Assert.Contains(typeof(ParkMark.Coordination.Offline.ConflictState), models);
    }

    /// <summary>Каждое значение модели переводится в контракт и обратно в то же значение, и наоборот.</summary>
    [Theory]
    [MemberData(nameof(Pairs))]
    public void TranslationIsCompleteAndReversible(Type model, Type contract)
    {
        Assert.True(contract.IsEnum, $"{contract.Name} — не перечисление.");
        Assert.NotEqual(model, contract);
        var toContract = Method("ToContract", model);
        var toModel = Method("ToModel", contract);
        Assert.Equal(model, toModel.ReturnType);

        foreach (var value in Enum.GetValues(model))
            Assert.Equal(value, toModel.Invoke(null, [toContract.Invoke(null, [value])]));
        var paired = Enum.GetValues(contract).Cast<object>().Where(value => !ContractOnly.Contains(value)).ToArray();
        foreach (var value in paired)
            Assert.Equal(value, toContract.Invoke(null, [toModel.Invoke(null, [value])]));
        Assert.Equal(Enum.GetValues(model).Length, paired.Length);
    }

    private static IEnumerable<MethodInfo> ToContractMethods() =>
        typeof(ContractEnums).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.Name == "ToContract" && method.GetParameters() is [{ ParameterType.IsEnum: true }]);

    private static MethodInfo Method(string name, Type parameter) =>
        typeof(ContractEnums).GetMethod(name, BindingFlags.Public | BindingFlags.Static, [parameter])
        ?? throw new InvalidOperationException($"В ContractEnums нет {name}({parameter.Name}).");
}
