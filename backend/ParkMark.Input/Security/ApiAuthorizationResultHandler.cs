using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using ParkMark.Coordination;
using ParkMark.Input.Api.Results;

namespace ParkMark.Input.Security;

/// <summary>
/// Отказы доступа в формате <c>ApiProblem</c>: нет, неверный или истёкший access-токен — <c>401 unauthenticated</c> с
/// заголовком <c>WWW-Authenticate</c> схемы Bearer; не хватает прав — <c>403 forbidden</c>.
/// </summary>
internal sealed class ApiAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    /// <inheritdoc />
    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Challenged)
        {
            // Схема Bearer ставит 401 и WWW-Authenticate, тело — ApiProblem.
            await context.ChallengeAsync();
            await ApiProblemWriter.WriteAsync(context, CoordinationErrorCodes.Unauthenticated, ct: context.RequestAborted);
            return;
        }

        if (authorizeResult.Forbidden)
        {
            await ApiProblemWriter.WriteAsync(context, CoordinationErrorCodes.Forbidden, ct: context.RequestAborted);
            return;
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
