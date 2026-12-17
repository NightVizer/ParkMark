using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ParkMark.Input.Security;
using ParkMark.Models;

namespace ParkMark.Input.Tests.Infrastructure;

/// <summary>Access-токены для тестов, которым нужен вошедший пользователь, но не нужна база данных.</summary>
public static class TestAccessTokens
{
    /// <summary>
    /// Клиент с access-токеном, который выпустило само приложение, для пользователя <paramref name="userId"/> (по
    /// умолчанию — нового) с ролью <paramref name="role"/>.
    /// </summary>
    public static HttpClient CreateAuthorizedClient(
        this WebApplicationFactory<Program> application,
        UserRole role = UserRole.Employee,
        Guid? userId = null)
    {
        var client = application.CreateClient();
        var token = application.Services.GetRequiredService<IAccessTokenIssuer>().Issue(userId ?? Guid.NewGuid(), role);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.Value);
        return client;
    }

    /// <summary>Полезная нагрузка access-токена (JWT) без проверки подписи.</summary>
    public static JsonObject ReadPayload(string token)
    {
        var part = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        part = part.PadRight(part.Length + ((4 - (part.Length % 4)) % 4), '=');
        return JsonNode.Parse(Convert.FromBase64String(part))!.AsObject();
    }

    /// <summary>Тот же токен с подменённой полезной нагрузкой; подпись остаётся от исходного, поэтому он поддельный.</summary>
    public static string WithPayload(string token, JsonObject payload)
    {
        var parts = token.Split('.');
        parts[1] = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload.ToJsonString()))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return string.Join('.', parts);
    }
}
