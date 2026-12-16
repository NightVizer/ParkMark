using System.Reflection;
using System.Reflection.Emit;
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

    private static readonly IReadOnlyDictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    /// <summary>
    /// Ни сигнатуры, ни тела методов контроллеров (вместе с их конечными автоматами <c>async</c> и замыканиями) не
    /// упоминают типы этих слоёв.
    /// </summary>
    [Fact]
    public void ControllersDoNotDependOnDataAccessRulesOrChannels()
    {
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract)
            .ToArray();
        Assert.NotEmpty(controllers);

        var violations = controllers
            .SelectMany(controller => WithNested(controller)
                .SelectMany(ReferencedTypes)
                .Select(type => $"{controller.Name} → {type.FullName}"))
            .Where(violation => ForbiddenNamespaces.Any(ns => violation.Contains($"→ {ns}", StringComparison.Ordinal)))
            .Distinct()
            .ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    /// <summary>Проверка видит обращение в теле метода, а не только в сигнатуре.</summary>
    [Fact]
    public void BodyReferencesAreDetected()
    {
        var referenced = WithNested(typeof(Probe)).SelectMany(ReferencedTypes).ToArray();

        Assert.Contains(typeof(ParkMark.DataAccess.DataAccessRegistration), referenced);
    }

    private static IEnumerable<Type> WithNested(Type type) =>
        type.GetNestedTypes(Members).SelectMany(WithNested).Prepend(type);

    private static IEnumerable<Type> ReferencedTypes(Type type)
    {
        var methods = type.GetMethods(Members).Cast<MethodBase>().Concat(type.GetConstructors(Members)).ToArray();
        var signatures = methods.SelectMany(m => m.GetParameters()).Select(p => p.ParameterType)
            .Concat(methods.OfType<MethodInfo>().Select(m => m.ReturnType))
            .Concat(type.GetFields(Members).Select(f => f.FieldType))
            .Concat(type.GetProperties(Members).Select(p => p.PropertyType));
        var bodies = methods.SelectMany(BodyReferences);
        return signatures.Concat(bodies).SelectMany(Expand);
    }

    /// <summary>Типы, на которые ссылаются инструкции тела метода: вызовы, поля, создание объектов, приведения.</summary>
    private static IEnumerable<Type> BodyReferences(MethodBase method)
    {
        var body = method.GetMethodBody();
        if (body is null)
            yield break;

        foreach (var local in body.LocalVariables)
            yield return local.LocalType;

        var il = body.GetILAsByteArray() ?? [];
        var module = method.Module;
        Type[]? typeArguments = method.DeclaringType?.IsGenericType == true ? method.DeclaringType.GetGenericArguments() : null;
        Type[]? methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;

        for (var position = 0; position < il.Length;)
        {
            var value = il[position] == 0xFE ? (short)(0xFE00 | il[position + 1]) : il[position];
            var code = OpCodesByValue[value];
            position += code.Size;

            switch (code.OperandType)
            {
                case OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok:
                    var member = module.ResolveMember(BitConverter.ToInt32(il, position), typeArguments, methodArguments);
                    if (member is Type referenced)
                        yield return referenced;
                    else if (member?.DeclaringType is { } declaring)
                        yield return declaring;
                    if (member is MethodInfo called)
                        yield return called.ReturnType;
                    position += 4;
                    break;
                case OperandType.InlineSwitch:
                    position += 4 + (4 * BitConverter.ToInt32(il, position));
                    break;
                default:
                    position += OperandSize(code.OperandType);
                    break;
            }
        }
    }

    private static int OperandSize(OperandType operand) => operand switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        _ => 4
    };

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

    /// <summary>Образец нарушения: обращение к доступу к БД только в теле метода, без локальной переменной.</summary>
    private static class Probe
    {
        public static async Task<int> UseAsync()
        {
            await Task.Yield();
            return ParkMark.DataAccess.DataAccessRegistration
                .AddDataAccess(new Microsoft.Extensions.DependencyInjection.ServiceCollection(), (_, _) => { })
                .Count;
        }
    }
}
