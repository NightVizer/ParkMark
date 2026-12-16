using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace ParkMark.Input.Tests.Architecture;

/// <summary>
/// Требование доски: контроллеры не обращаются к репозиториям, правилам и внешним каналам — только к координации.
/// </summary>
public sealed class ControllerDependencyTests
{
    private static readonly string[] ForbiddenNamespaces =
    [
        "ParkMark.DataAccess",
        "ParkMark.BusinessLogic",
        "ParkMark.ExternalChannels"
    ];

    private const BindingFlags Members =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>Ни конструктор, ни поля, ни методы контроллеров не упоминают типы этих слоёв.</summary>
    [Fact]
    public void ControllersDoNotDependOnDataAccessRulesOrChannels()
    {
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract)
            .ToArray();
        Assert.Equal(13, controllers.Length);

        var violations = controllers
            .SelectMany(controller => ReferencedTypes(controller).Select(type => (controller, type)))
            .Where(pair => ForbiddenNamespaces.Any(ns => pair.type.Namespace?.StartsWith(ns, StringComparison.Ordinal) == true))
            .Select(pair => $"{pair.controller.Name} → {pair.type.FullName}")
            .Distinct()
            .ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    private static IEnumerable<Type> ReferencedTypes(Type controller)
    {
        var direct = controller.GetConstructors(Members).SelectMany(c => c.GetParameters()).Select(p => p.ParameterType)
            .Concat(controller.GetFields(Members).Select(f => f.FieldType))
            .Concat(controller.GetProperties(Members).Select(p => p.PropertyType))
            .Concat(controller.GetMethods(Members).SelectMany(m =>
                m.GetParameters().Select(p => p.ParameterType)
                    .Concat(m.GetMethodBody()?.LocalVariables.Select(v => v.LocalType) ?? [])
                    .Append(m.ReturnType)));
        return direct.SelectMany(Expand);
    }

    private static IEnumerable<Type> Expand(Type type)
    {
        yield return type;
        if (type.HasElementType)
        {
            foreach (var inner in Expand(type.GetElementType()!))
                yield return inner;
        }

        if (type.IsGenericType)
        {
            foreach (var inner in type.GetGenericArguments().SelectMany(Expand))
                yield return inner;
        }
    }
}
