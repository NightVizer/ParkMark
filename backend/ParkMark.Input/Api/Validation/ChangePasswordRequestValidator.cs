using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Validation;

/// <summary>
/// Новый пароль, пустой после обрезки пробелов, — ошибка поля <c>newPassword</c> до координации. Прочие требования к
/// паролю проверяет модель, и её отказ остаётся <c>validation_failed</c> без поля.
/// </summary>
internal sealed class ChangePasswordRequestValidator : RequestValidator<ChangePasswordRequest>
{
    /// <inheritdoc />
    protected override void Validate(ChangePasswordRequest request, ValidationErrors errors)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword))
            errors.Add("newPassword", ValidationErrors.InvalidValue);
    }
}
