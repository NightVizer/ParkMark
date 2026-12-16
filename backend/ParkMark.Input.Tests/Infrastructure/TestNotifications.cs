using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Coordination;
using ParkMark.Coordination.Bookings;

namespace ParkMark.Input.Tests.Infrastructure;

/// <summary>Бронь и уведомления через HTTP для тестов на настоящей координации.</summary>
public static class TestNotifications
{
    /// <summary>Путь брони.</summary>
    public const string BookingsPath = "/api/v1/bookings";
    /// <summary>Путь уведомлений.</summary>
    public const string NotificationsPath = "/api/v1/notifications";
    /// <summary>Путь числа непрочитанных уведомлений.</summary>
    public const string UnreadCountPath = "/api/v1/notifications/unread-count";

    /// <summary>Срок первого часа брони, созданной в начале теста.</summary>
    public static readonly DateTimeOffset FirstDeadline = InputTestApplication.StartTime.AddHours(1);

    /// <summary>
    /// Бронирует место от имени вошедшего сотрудника <paramref name="employeeId"/> и наступает срок первого часа: бронь
    /// получает предложение продления, а сотрудник — уведомление. Возвращает свежий access-токен (прежний истёк за
    /// час) и ID брони.
    /// </summary>
    public static async Task<(string AccessToken, string BookingId)> OfferExtensionAsync(
        this InputTestApplication app, HttpClient client, string employeeId, string accessToken)
    {
        using var created = await client.SendWithTokenAsync(HttpMethod.Post, BookingsPath, accessToken);
        var bookingId = (await created.ReadJsonAsync(HttpStatusCode.Created))["id"]!.GetValue<string>();
        app.Time.SetUtcNow(FirstDeadline);
        await app.ProcessDueDeadlinesAsync();
        return ((await client.LoginAsync(employeeId)).AccessToken(), bookingId);
    }

    /// <summary>Один проход сроков броней, как у «Запуска по времени».</summary>
    public static Task<DueRunReport> ProcessDueDeadlinesAsync(this InputTestApplication app) =>
        app.CallAsync<IBookingCoordinator, DueRunReport>(
            bookings => bookings.ProcessDueDeadlinesAsync(CancellationToken.None));

    /// <summary>Единственное уведомление в списке сотрудника; падает, если их не одно.</summary>
    public static async Task<JsonNode> SingleNotificationAsync(this HttpClient client, string accessToken)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, NotificationsPath, accessToken);
        return Assert.Single((await response.ReadJsonAsync(HttpStatusCode.OK))["items"]!.AsArray())!;
    }

    /// <summary>Число непрочитанных уведомлений сотрудника; проверяет, что в ответе только это поле.</summary>
    public static async Task<int> UnreadCountAsync(this HttpClient client, string accessToken)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, UnreadCountPath, accessToken);
        var count = (await response.ReadJsonAsync(HttpStatusCode.OK)).AsObject();
        Assert.Equal(["unreadCount"], count.Select(property => property.Key));
        return count["unreadCount"]!.GetValue<int>();
    }
}
