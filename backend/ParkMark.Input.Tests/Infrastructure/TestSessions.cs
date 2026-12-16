using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace ParkMark.Input.Tests.Infrastructure;

/// <summary>
/// Вход через HTTP для тестов на настоящей координации: регистрация, вход, части ответа входа и запросы с
/// access-токеном.
/// </summary>
public static class TestSessions
{
    /// <summary>Пароль, с которым тесты регистрируют сотрудников.</summary>
    public const string Password = "Secret#Pass1";

    /// <summary>Регистрирует сотрудника через HTTP и возвращает тело ответа: профиль и пару токенов.</summary>
    public static async Task<JsonNode> RegisterAsync(
        this HttpClient client,
        string employeeId,
        string lastName = "Тестов",
        string firstName = "Тест",
        string? middleName = null)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            employeeId,
            password = Password,
            firstName,
            lastName,
            middleName
        });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Регистрация не прошла: {(int)response.StatusCode} {text}");
        return JsonNode.Parse(text)!;
    }

    /// <summary>Входит через HTTP и возвращает тело ответа: профиль и пару токенов.</summary>
    public static async Task<JsonNode> LoginAsync(this HttpClient client, string login, string password = Password)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { login, password });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Вход не прошёл: {(int)response.StatusCode} {text}");
        return JsonNode.Parse(text)!;
    }

    /// <summary>Access-токен из ответа регистрации или входа.</summary>
    public static string AccessToken(this JsonNode auth) => auth["tokens"]!["accessToken"]!.GetValue<string>();

    /// <summary>Refresh-токен из ответа регистрации или входа.</summary>
    public static string RefreshToken(this JsonNode auth) => auth["tokens"]!["refreshToken"]!.GetValue<string>();

    /// <summary>ID пользователя из ответа регистрации или входа.</summary>
    public static Guid UserId(this JsonNode auth) => Guid.Parse(auth["profile"]!["id"]!.GetValue<string>());

    /// <summary>Значение JSON с датой и временем (ISO 8601) как <see cref="DateTimeOffset"/>.</summary>
    public static DateTimeOffset GetTime(this JsonNode value) =>
        DateTimeOffset.Parse(value.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Отправляет запрос с access-токеном и необязательным телом JSON.</summary>
    public static async Task<HttpResponseMessage> SendWithTokenAsync(
        this HttpClient client, HttpMethod method, string path, string accessToken, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    /// <summary>Читает тело успешного ответа как JSON; падает с текстом ответа, если статус другой.</summary>
    public static async Task<JsonNode> ReadJsonAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"Ожидался {(int)status}, получен {(int)response.StatusCode}: {text}");
        return JsonNode.Parse(text)!;
    }
}
