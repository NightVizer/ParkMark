using System.Collections;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization.Metadata;

namespace ParkMark.Input.Api.Validation;

/// <summary>
/// Проверка обязательных полей тела запроса с путями полей. System.Text.Json сам отвергает пропущенное
/// <c>required</c>-поле, но называет только объект, а не поле. Поэтому при чтении запроса проверка отключается, а
/// каждое прочитанное обязательное поле запоминается; после привязки <see cref="AddMissing"/> называет пропущенные поля по
/// пути JSON, например <c>events[1].sequence</c>. Работает для всех DTO сразу, без кода на каждый DTO.
/// </summary>
internal static class RequiredMembers
{
    private static readonly ConditionalWeakTable<object, HashSet<string>> Present = new();
    private static readonly ConcurrentDictionary<Type, ObjectShape> Shapes = new();

    /// <summary>
    /// Модификатор контракта JSON для чтения запросов: снимает проверку <c>required</c> и запоминает присутствие
    /// обязательных полей.
    /// </summary>
    public static void TrackPresence(JsonTypeInfo info)
    {
        if (info.Kind != JsonTypeInfoKind.Object)
            return;

        var required = new List<string>();
        foreach (var property in info.Properties)
        {
            if (!property.IsRequired || property.Set is not { } set)
                continue;

            var name = property.Name;
            property.IsRequired = false;
            property.Set = (target, value) =>
            {
                set(target, value);
                Present.GetOrCreateValue(target).Add(name);
            };
            required.Add(name);
        }

        var children = info.Properties
            .Where(property => property.Get is not null)
            .Select(property => (property.Name, property.Get!))
            .ToArray();
        Shapes[info.Type] = new ObjectShape(required, children);
    }

    /// <summary>Добавляет в <paramref name="errors"/> каждое пропущенное обязательное поле прочитанного тела.</summary>
    public static void AddMissing(object? value, ValidationErrors errors) => AddMissing(value, string.Empty, errors);

    private static void AddMissing(object? value, string path, ValidationErrors errors)
    {
        switch (value)
        {
            case null or string:
                return;
            case IEnumerable items when !Shapes.ContainsKey(value.GetType()):
                var index = 0;
                foreach (var item in items)
                    AddMissing(item, $"{path}[{index++}]", errors);
                return;
        }

        if (!Shapes.TryGetValue(value.GetType(), out var shape))
            return;

        Present.TryGetValue(value, out var present);
        foreach (var name in shape.Required.Where(name => present?.Contains(name) != true))
            errors.Add(Join(path, name), ValidationErrors.MissingField);

        foreach (var (name, get) in shape.Children)
            AddMissing(get(value), Join(path, name), errors);
    }

    private static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    private sealed record ObjectShape(
        IReadOnlyList<string> Required,
        IReadOnlyList<(string Name, Func<object, object?> Get)> Children);
}
