using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ParkMark.Coordination;
using ParkMark.Input.Api.Results;

namespace ParkMark.Input.Api.Validation;

/// <summary>
/// Особая структурная проверка запроса, которую не выразить привязкой. Точка расширения: фильтр берёт все валидаторы
/// из DI. Валидатор не бросает исключений на плохой вход, а только добавляет ошибки.
/// </summary>
internal interface IRequestValidator
{
    /// <summary>Проверяет аргумент действия, если это DTO его вида; иначе ничего не делает.</summary>
    void Validate(object argument, ValidationErrors errors);
}

/// <summary>Валидатор одного DTO: пропускает аргументы других типов.</summary>
internal abstract class RequestValidator<T> : IRequestValidator
{
    /// <inheritdoc />
    public void Validate(object argument, ValidationErrors errors)
    {
        if (argument is T request)
            Validate(request, errors);
    }

    /// <summary>Добавляет ошибки структуры запроса.</summary>
    protected abstract void Validate(T request, ValidationErrors errors);
}

/// <summary>
/// Перед действием переводит ошибки привязки, пропущенные обязательные поля и ошибки валидаторов в
/// <c>400 validation_failed</c>. Координация в этом случае не вызывается.
/// </summary>
internal sealed class RequestValidationFilter(
    IApiResponder responder,
    IEnumerable<IRequestValidator> validators) : IAsyncActionFilter
{
    /// <inheritdoc />
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var bodyParameters = context.ActionDescriptor.Parameters
            .Where(parameter => parameter.BindingInfo?.BindingSource == BindingSource.Body)
            .Select(parameter => parameter.Name)
            .ToArray();

        var errors = new ValidationErrors();
        foreach (var name in bodyParameters)
            RequiredMembers.AddMissing(context.ActionArguments.TryGetValue(name, out var body) ? body : null, errors);
        errors.AddModelState(context.ModelState, bodyParameters);

        if (!errors.HasErrors)
        {
            foreach (var argument in context.ActionArguments.Values.OfType<object>())
            {
                foreach (var validator in validators)
                    validator.Validate(argument, errors);
            }
        }

        if (errors.HasErrors)
        {
            context.Result = responder.Problem(CoordinationErrorCodes.ValidationFailed, errors.ToDictionary());
            return;
        }

        await next();
    }
}
