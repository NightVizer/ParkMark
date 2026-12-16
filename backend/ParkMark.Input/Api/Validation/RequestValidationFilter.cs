using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ParkMark.Input.Api.Results;

namespace ParkMark.Input.Api.Validation;

/// <summary>
/// Особая структурная проверка DTO, которую не выразить привязкой. Точка расширения: фильтр находит валидаторы DTO в
/// DI. Валидатор не бросает исключений на плохой вход, а только добавляет ошибки.
/// </summary>
internal interface IRequestValidator<in T>
{
    /// <summary>Добавляет ошибки структуры запроса.</summary>
    void Validate(T request, ValidationErrors errors);
}

/// <summary>
/// Перед действием переводит ошибки привязки, пропущенные обязательные поля и ошибки валидаторов DTO в
/// <c>400 validation_failed</c>. Координация в этом случае не вызывается.
/// </summary>
internal sealed class RequestValidationFilter(IApiResponder responder) : IAsyncActionFilter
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
            RequiredMembers.Collect(context.ActionArguments.TryGetValue(name, out var body) ? body : null, errors);
        errors.AddModelState(context.ModelState, bodyParameters);

        if (!errors.Any)
        {
            foreach (var argument in context.ActionArguments.Values.OfType<object>())
                RunValidators(context.HttpContext.RequestServices, argument, errors);
        }

        if (errors.Any)
        {
            context.Result = responder.Problem(ApiErrorCatalog.ValidationFailed, errors.ToDictionary());
            return;
        }

        await next();
    }

    private static void RunValidators(IServiceProvider services, object argument, ValidationErrors errors)
    {
        var validatorType = typeof(IRequestValidator<>).MakeGenericType(argument.GetType());
        foreach (var validator in services.GetServices(validatorType).OfType<object>())
        {
            validatorType.GetMethod(nameof(IRequestValidator<object>.Validate))!
                .Invoke(validator, [argument, errors]);
        }
    }
}
