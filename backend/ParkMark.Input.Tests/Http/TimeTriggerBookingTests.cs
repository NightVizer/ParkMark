using System.Net;
using ParkMark.Coordination.Notifications;
using ParkMark.Input.Tests.Infrastructure;
using ParkMark.Models.Entity;

namespace ParkMark.Input.Tests.Http;

/// <summary>«Запуск по времени» на настоящей координации и PostgreSQL: сроки брони срабатывают без запроса сотрудника.</summary>
[Collection(PostgresCollection.Name)]
public sealed class TimeTriggerBookingTests(PostgresDatabase database) : IAsyncLifetime
{
    private InputTestApplication? _app;

    private InputTestApplication App => _app ?? throw new InvalidOperationException("Приложение теста не запущено.");

    /// <summary>Приложение с включённым циклом и интервалом 5 секунд.</summary>
    public async Task InitializeAsync() => _app = await InputTestApplication.StartAsync(
        database,
        settings: new Dictionary<string, string>
        {
            ["TimeTriggers:Enabled"] = "true",
            ["TimeTriggers:Interval"] = "00:00:05"
        });

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>
    /// Часы сдвинуты за срок первого часа — цикл сам обрабатывает срок: бронь через HTTP показывает предложение
    /// продления со сроком окна ответа, уведомление о предложении сохранено.
    /// </summary>
    [Fact]
    public async Task FirstHourDeadlineOffersExtensionWithoutRequest()
    {
        await App.AddFloorAsync("1", new ParkingSpot("1-1"));
        using var client = App.CreateClient();
        var auth = await client.RegisterAsync("EMP001");
        using (var created = await client.SendWithTokenAsync(HttpMethod.Post, BookingTests.BookingsPath, auth.AccessToken()))
            await created.ReadJsonAsync(HttpStatusCode.Created);

        App.Time.Advance(TimeSpan.FromHours(1));
        await App.Log.WaitForAsync(entry =>
            entry.Property("EventCode") == "time-trigger.completed"
            && entry.Property("Job") == "booking-deadlines"
            && entry.Property("Handled") == "1");

        var token = (await client.LoginAsync("EMP001")).AccessToken();
        using var response = await client.SendWithTokenAsync(HttpMethod.Get, BookingTests.CurrentPath, token);
        var booking = await response.ReadJsonAsync(HttpStatusCode.OK);
        Assert.Equal("ExtensionOffered", booking["status"]!.GetValue<string>());
        Assert.True(booking["extensionOffered"]!.GetValue<bool>());
        Assert.Equal(InputTestApplication.StartTime.AddHours(1).AddMinutes(10), booking["deadlineAt"]!.GetTime());
        Assert.Equal(1, await App.CallAsync<INotificationCoordinator, int>(
            notifications => notifications.GetUnreadCountAsync(auth.UserId(), CancellationToken.None)));
    }
}
