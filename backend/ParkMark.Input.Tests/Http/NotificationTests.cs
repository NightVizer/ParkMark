using System.Net;
using System.Text.Json.Nodes;
using ParkMark.Coordination;
using ParkMark.Coordination.Bookings;
using ParkMark.Coordination.ParkingActions;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>Уведомления сотрудника через HTTP на настоящей координации и PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed class NotificationTests(PostgresDatabase database) : IAsyncLifetime
{
    /// <summary>Путь уведомлений.</summary>
    internal const string NotificationsPath = "/api/v1/notifications";
    /// <summary>Путь числа непрочитанных уведомлений.</summary>
    internal const string UnreadCountPath = "/api/v1/notifications/unread-count";

    /// <summary>Срок первого часа брони, созданной в начале теста.</summary>
    private static readonly DateTimeOffset FirstDeadline = InputTestApplication.StartTime.AddHours(1);

    /// <summary>Полночь парковки (Москва), которой заканчивается первый день теста: 15.12.2026 00:00 МСК.</summary>
    private static readonly DateTimeOffset FirstMidnight = new(2026, 12, 14, 21, 0, 0, TimeSpan.Zero);

    private InputTestApplication? _app;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <inheritdoc />
    public async Task InitializeAsync() => _app = await InputTestApplication.StartAsync(database);

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Предложение продления, созданное сроком первого часа, видно в списке: тип строкой, заголовок, текст, время
    /// создания, ссылка на бронь; места нет (скрытое закрепление), не прочитано. Счётчик непрочитанных — 1.
    /// </summary>
    [Fact]
    public async Task NotificationCreatedByScenarioIsListedAndCountedAsUnread()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var (token, bookingId) = await OfferExtensionAsync(client, "EMP001");

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, NotificationsPath, token);

        var page = (await response.ReadJsonAsync(HttpStatusCode.OK)).AsObject();
        Assert.Equal(["items", "nextCursor"], page.Select(property => property.Key));
        Assert.Null(page["nextCursor"]);
        var notification = Assert.Single(page["items"]!.AsArray())!.AsObject();
        Assert.Equal(
            ["id", "type", "title", "body", "reason", "createdAt", "readAt", "bookingId", "spot"],
            notification.Select(property => property.Key));
        Assert.NotEqual(Guid.Empty, Guid.Parse(notification["id"]!.GetValue<string>()));
        Assert.Equal("BookingExtensionOffered", notification["type"]!.GetValue<string>());
        Assert.False(string.IsNullOrWhiteSpace(notification["title"]!.GetValue<string>()));
        Assert.False(string.IsNullOrWhiteSpace(notification["body"]!.GetValue<string>()));
        Assert.Equal(FirstDeadline, notification["createdAt"]!.GetTime());
        Assert.Null(notification["readAt"]);
        Assert.Equal(bookingId, notification["bookingId"]!.GetValue<string>());
        Assert.Null(notification["spot"]);
        Assert.Equal(1, await UnreadCountAsync(client, token));
    }

    /// <summary>Чужих уведомлений в списке нет, счётчик другого сотрудника — 0.</summary>
    [Fact]
    public async Task OtherEmployeeSeesNoForeignNotifications()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        await client.RegisterAsync("EMP002");
        await OfferExtensionAsync(client, "EMP001");
        var stranger = (await client.LoginAsync("EMP002")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, NotificationsPath, stranger);

        var page = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Empty(page["items"]!.AsArray());
        Assert.Equal(0, await UnreadCountAsync(client, stranger));
    }

    /// <summary>
    /// Список постранично, новые первыми: страница из одного уведомления даёт курсор, по нему — следующее, у последней
    /// страницы курсора нет.
    /// </summary>
    [Fact]
    public async Task ListIsPagedNewestFirst()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        await OfferExtensionAsync(client, "EMP001");
        App.Time.SetUtcNow(FirstDeadline.AddMinutes(10));
        await ProcessDueDeadlinesAsync();
        var token = (await client.LoginAsync("EMP001")).AccessToken();

        using var firstResponse = await client.SendWithTokenAsync(HttpMethod.Get, $"{NotificationsPath}?limit=1", token);
        var first = await firstResponse.ReadJsonAsync(HttpStatusCode.OK);
        var cursor = first["nextCursor"]!.GetValue<string>();
        using var secondResponse = await client.SendWithTokenAsync(
            HttpMethod.Get, $"{NotificationsPath}?limit=1&cursor={Uri.EscapeDataString(cursor)}", token);
        var second = await secondResponse.ReadJsonAsync(HttpStatusCode.OK);

        Assert.Equal("BookingEnded", Assert.Single(first["items"]!.AsArray())!["type"]!.GetValue<string>());
        Assert.Equal("BookingExtensionOffered", Assert.Single(second["items"]!.AsArray())!["type"]!.GetValue<string>());
        Assert.Null(second["nextCursor"]);
        Assert.Equal(2, await UnreadCountAsync(client, token));
    }

    /// <summary>Размер страницы меньше 1 — <c>400 validation_failed</c>.</summary>
    [Fact]
    public async Task ZeroLimitIsValidationFailed()
    {
        using var client = App.CreateClient();
        var token = (await client.RegisterAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, $"{NotificationsPath}?limit=0", token);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.BadRequest, "validation_failed");
    }

    /// <summary>Ночной вопрос ссылается на место: ID, номер, этаж и статус места.</summary>
    [Fact]
    public async Task NightQuestionLinksToSpotWithFloor()
    {
        var spot = new ParkingSpot("1-1");
        var floorId = await App.AddFloorAsync("1", spot);
        using var client = App.CreateClient();
        await client.OccupyAsync(App, (await client.RegisterAsync("EMP001")).AccessToken(), spot.Id);
        await ProcessDueMidnightsAsync();
        App.Time.SetUtcNow(FirstMidnight);
        await ProcessDueMidnightsAsync();
        var token = (await client.LoginAsync("EMP001")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, NotificationsPath, token);

        var notification = Assert.Single((await response.ReadJsonAsync(HttpStatusCode.OK))["items"]!.AsArray())!;
        Assert.Equal("NightConfirmationRequested", notification["type"]!.GetValue<string>());
        Assert.Null(notification["bookingId"]);
        var linked = notification["spot"]!;
        Assert.Equal(spot.Id.ToString(), linked["spotId"]!.GetValue<string>());
        Assert.Equal("1-1", linked["number"]!.GetValue<string>());
        Assert.Equal(floorId.ToString(), linked["floorId"]!.GetValue<string>());
        Assert.Equal("1", linked["floorNumber"]!.GetValue<string>());
        Assert.Equal("Questioned", linked["status"]!.GetValue<string>());
    }

    /// <summary>Своё уведомление по ID — <c>200</c> с тем же уведомлением, что в списке.</summary>
    [Fact]
    public async Task GetReturnsOwnNotification()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var (token, _) = await OfferExtensionAsync(client, "EMP001");
        var listed = await SingleNotificationAsync(client, token);

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Get, $"{NotificationsPath}/{listed["id"]!.GetValue<string>()}", token);

        var notification = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.True(JsonNode.DeepEquals(listed, notification), $"Уведомление {notification} отличается от {listed}.");
    }

    /// <summary>Чужое уведомление — <c>404 notification_not_found</c>: оно не отличается от несуществующего.</summary>
    [Fact]
    public async Task GetSomeoneElsesNotificationIsNotFound()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        await client.RegisterAsync("EMP002");
        var (token, _) = await OfferExtensionAsync(client, "EMP001");
        var id = (await SingleNotificationAsync(client, token))["id"]!.GetValue<string>();
        var stranger = (await client.LoginAsync("EMP002")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Get, $"{NotificationsPath}/{id}", stranger);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.NotFound, "notification_not_found");
    }

    /// <summary>
    /// Прочтение — <c>204</c>: счётчик непрочитанных уменьшается, у уведомления время прочтения. Повтор — тоже
    /// <c>204</c>, время первого прочтения сохраняется.
    /// </summary>
    [Fact]
    public async Task MarkReadDecreasesUnreadCountAndKeepsFirstReadTime()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var (token, _) = await OfferExtensionAsync(client, "EMP001");
        var id = (await SingleNotificationAsync(client, token))["id"]!.GetValue<string>();
        App.Time.Advance(TimeSpan.FromMinutes(1));
        var readAt = App.Time.GetUtcNow();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, $"{NotificationsPath}/{id}/read", token);
        App.Time.Advance(TimeSpan.FromMinutes(1));
        using var repeated = await client.SendWithTokenAsync(HttpMethod.Post, $"{NotificationsPath}/{id}/read", token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, repeated.StatusCode);
        Assert.Equal(0, await UnreadCountAsync(client, token));
        Assert.Equal(readAt, (await SingleNotificationAsync(client, token))["readAt"]!.GetTime());
    }

    /// <summary>Прочтение чужого уведомления — <c>404 notification_not_found</c>, у владельца оно не прочитано.</summary>
    [Fact]
    public async Task MarkReadOfSomeoneElsesNotificationIsNotFound()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        await client.RegisterAsync("EMP002");
        var (token, _) = await OfferExtensionAsync(client, "EMP001");
        var id = (await SingleNotificationAsync(client, token))["id"]!.GetValue<string>();
        var stranger = (await client.LoginAsync("EMP002")).AccessToken();

        using var response = await client.SendWithTokenAsync(HttpMethod.Post, $"{NotificationsPath}/{id}/read", stranger);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.NotFound, "notification_not_found");
        Assert.Equal(1, await UnreadCountAsync(client, token));
    }

    /// <summary>Список уведомлений без access-токена — <c>401 unauthenticated</c>.</summary>
    [Fact]
    public async Task ListWithoutTokenIsUnauthenticated()
    {
        using var client = App.CreateClient();

        using var response = await client.GetAsync(NotificationsPath);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    /// <summary>
    /// Регистрирует сотрудника, бронирует место и наступает срок первого часа: бронь получает предложение продления, а
    /// сотрудник — уведомление. Возвращает свежий access-токен (прежний истёк за час) и ID брони.
    /// </summary>
    private async Task<(string AccessToken, string BookingId)> OfferExtensionAsync(HttpClient client, string employeeId)
    {
        var token = (await client.RegisterAsync(employeeId)).AccessToken();
        using var created = await client.SendWithTokenAsync(HttpMethod.Post, BookingTests.BookingsPath, token);
        var bookingId = (await created.ReadJsonAsync(HttpStatusCode.Created))["id"]!.GetValue<string>();
        App.Time.SetUtcNow(FirstDeadline);
        await ProcessDueDeadlinesAsync();
        return ((await client.LoginAsync(employeeId)).AccessToken(), bookingId);
    }

    private Task<DueRunReport> ProcessDueDeadlinesAsync() =>
        App.CallAsync<IBookingCoordinator, DueRunReport>(
            bookings => bookings.ProcessDueDeadlinesAsync(CancellationToken.None));

    private Task<DueRunReport> ProcessDueMidnightsAsync() =>
        App.CallAsync<IParkingDayCoordinator, DueRunReport>(
            parkingDay => parkingDay.ProcessDueMidnightsAsync(CancellationToken.None));

    private static async Task<JsonNode> SingleNotificationAsync(HttpClient client, string token)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, NotificationsPath, token);
        return Assert.Single((await response.ReadJsonAsync(HttpStatusCode.OK))["items"]!.AsArray())!;
    }

    private static async Task<int> UnreadCountAsync(HttpClient client, string token)
    {
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, UnreadCountPath, token);
        var count = (await response.ReadJsonAsync(HttpStatusCode.OK)).AsObject();
        Assert.Equal(["unreadCount"], count.Select(property => property.Key));
        return count["unreadCount"]!.GetValue<int>();
    }
}
