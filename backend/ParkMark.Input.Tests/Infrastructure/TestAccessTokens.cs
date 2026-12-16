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
}
