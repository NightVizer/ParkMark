using Microsoft.AspNetCore.Mvc;

namespace ParkMark.Input.Api.OpenApi;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class ApiStubAttribute : ProducesResponseTypeAttribute
{
    /// <summary>Задаёт ответ <c>501 Not Implemented</c> для операции, реализованной как заглушка.</summary>
    public ApiStubAttribute() : base(StatusCodes.Status501NotImplemented)
    {
        Description = "Операция пока работает как заглушка.";
    }
}
