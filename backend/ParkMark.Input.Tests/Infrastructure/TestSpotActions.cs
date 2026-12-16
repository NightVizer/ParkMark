using System.Net;

namespace ParkMark.Input.Tests.Infrastructure;

/// <summary>Действия над местом через HTTP для тестов на настоящей координации.</summary>
public static class TestSpotActions
{
    /// <summary>
    /// Тело «Занял» или «Освободить»: новый или указанный <c>clientEventId</c>, отметка на устройстве за 5 секунд до
    /// текущего времени приложения.
    /// </summary>
    public static object ManualAction(this InputTestApplication app, Guid? clientEventId = null) => new
    {
        clientEventId = clientEventId ?? Guid.NewGuid(),
        deviceCreatedAt = app.Time.GetUtcNow().AddSeconds(-5)
    };

    /// <summary>Отправляет действие над местом (<c>occupy</c>, <c>release</c>, <c>night-check</c>, <c>move-answer</c>).</summary>
    public static Task<HttpResponseMessage> SendSpotActionAsync(
        this HttpClient client, string accessToken, Guid spotId, string action, object body) =>
        client.SendWithTokenAsync(HttpMethod.Post, $"/api/v1/spots/{spotId}/{action}", accessToken, body);

    /// <summary>Отправляет действие администратора над местом (<c>close</c>, <c>reopen</c>, <c>release</c>, <c>assign</c>).</summary>
    public static Task<HttpResponseMessage> SendAdminSpotActionAsync(
        this HttpClient client, string accessToken, Guid spotId, string action, object body) =>
        client.SendWithTokenAsync(HttpMethod.Post, $"/api/v1/admin/spots/{spotId}/{action}", accessToken, body);

    /// <summary>Отмечает «Занял» с новым <c>clientEventId</c>; падает, если ответ не <c>200</c>.</summary>
    public static async Task OccupyAsync(this HttpClient client, InputTestApplication app, string accessToken, Guid spotId)
    {
        using var response = await client.SendSpotActionAsync(accessToken, spotId, "occupy", app.ManualAction());
        await response.ReadJsonAsync(HttpStatusCode.OK);
    }
}
