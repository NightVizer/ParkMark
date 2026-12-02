namespace ParkMark.Input.Api.OpenApi;

/// <summary>Задаёт уровень доступа к операции для документа OpenAPI.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class ApiAccessAttribute(ApiAccessLevel level) : Attribute
{
    public ApiAccessLevel Level { get; } = level;
}

internal enum ApiAccessLevel
{
    Anonymous,
    Administrator
}
