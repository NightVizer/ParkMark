namespace ParkMark.Input.Api.OpenApi;

/// <summary>Связывает HTTP-статус с кодами ошибок операции в документе OpenAPI.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
internal sealed class ApiErrorsAttribute(int statusCode, params string[] codes) : Attribute
{
    public int StatusCode { get; } = statusCode;
    public string[] Codes { get; } = codes;
    public string? Description { get; set; }
}
