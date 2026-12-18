using ParkMark.Coordination.Accounts;
using ParkMark.Coordination.Tests.Infrastructure;
using ParkMark.DataAccess.Interfaces;
using ParkMark.Models;
using ParkMark.Models.Entity;

namespace ParkMark.Coordination.Tests.Accounts;

/// <summary>
/// Проверяет сеанс: хранение, ротацию и отзыв refresh-токенов, выход (вместе с отпиской устройства от push) и текущую
/// роль.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class SessionCoordinatorTests(PostgresDatabase database) : IAsyncLifetime
{
    private CoordinationTestHost _host = null!;

    /// <summary>Поднимает приложение на чистой базе.</summary>
    public async Task InitializeAsync() => _host = await CoordinationTestHost.StartAsync(database);

    /// <summary>Освобождает приложение.</summary>
    public async Task DisposeAsync() => await _host.DisposeAsync();

    /// <summary>Проверяет, что выданный refresh-токен хранится только хешем: по самому токену запись не найти.</summary>
    [Fact]
    public async Task StoredRefreshTokenIsKeptOnlyAsHash()
    {
        var user = await _host.RegisterAsync("EMP001");

        await _host.StoreRefreshTokenAsync(user.Id, "plain-refresh-token-1");

        var stored = Assert.Single(await _host.CallAsync<IRefreshTokenRepository, IReadOnlyList<RefreshToken>>(
            tokens => tokens.GetActiveByUserIdAsync(user.Id)));
        Assert.DoesNotContain("plain-refresh-token-1", stored.TokenHash, StringComparison.Ordinal);
        Assert.Null(await _host.CallAsync<IRefreshTokenRepository, RefreshToken?>(
            tokens => tokens.GetByHashAsync("plain-refresh-token-1")));
    }

    /// <summary>Проверяет, что ротация сохранённого токена возвращает пользователя с его ролью из БД.</summary>
    [Fact]
    public async Task RotatingStoredTokenReturnsUserWithCurrentRole()
    {
        var admin = await _host.RegisterAsync("ADM001");
        await _host.StoreRefreshTokenAsync(admin.Id, "token-1");

        var result = await _host.RotateRefreshTokenAsync("token-1", "token-2");

        Assert.Equal(ScenarioOutcome.Succeeded, result.Outcome);
        Assert.Equal(new SessionUserView(admin.Id, UserRole.Admin), result.Data);
    }

    /// <summary>Проверяет, что ротация сохраняет новый токен: его тоже можно обменять.</summary>
    [Fact]
    public async Task RotationIssuesNewTokenThatReplacesPreviousOne()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");

        await _host.RotateRefreshTokenAsync("token-1", "token-2");

        var next = await _host.RotateRefreshTokenAsync("token-2", "token-3");
        Assert.Equal(ScenarioOutcome.Succeeded, next.Outcome);
    }

    /// <summary>Проверяет, что неизвестный токен отклоняется как недействительный.</summary>
    [Fact]
    public async Task RotatingUnknownTokenIsRefusedAsInvalid()
    {
        var result = await _host.RotateRefreshTokenAsync("no-such-token", "token-2");

        Assert.Equal(ScenarioOutcome.Denied, result.Outcome);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, result.Error?.Code);
    }

    /// <summary>
    /// Проверяет, что токен, отозванный при выходе, отклоняется как недействительный, а прочие токены пользователя
    /// остаются действующими: это не повтор заменённого токена.
    /// </summary>
    [Fact]
    public async Task RotatingTokenRevokedAtLogoutIsRefusedWithoutRevokingOtherTokens()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "laptop-token");
        await _host.StoreRefreshTokenAsync(user.Id, "phone-token");
        await LogoutAsync(user.Id, "laptop-token");

        var result = await _host.RotateRefreshTokenAsync("laptop-token", "laptop-token-2");

        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, result.Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("phone-token", "phone-token-2")).Outcome);
    }

    /// <summary>
    /// Проверяет, что повтор токена, заменённого раньше окна терпимости (по умолчанию 30 секунд), отклоняется и
    /// отзывает все действующие токены пользователя: отзыв сохраняется вместе с отказом, в журнале событие кражи.
    /// Токены других пользователей не затрагиваются.
    /// </summary>
    [Fact]
    public async Task PresentingTokenReplacedBeforeGraceWindowRevokesAllUserTokensAndIsRefused()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await _host.StoreRefreshTokenAsync(user.Id, "laptop-token");
        await _host.StoreRefreshTokenAsync(user.Id, "phone-token");
        await _host.StoreRefreshTokenAsync(other.Id, "other-token");
        await _host.RotateRefreshTokenAsync("laptop-token", "laptop-token-2");
        _host.Time.Advance(TimeSpan.FromSeconds(31));

        var replay = await _host.RotateRefreshTokenAsync("laptop-token", "stolen-token");

        Assert.Equal(ScenarioOutcome.Denied, replay.Outcome);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, replay.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("laptop-token-2", "x-1")).Error?.Code);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("phone-token", "x-2")).Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("other-token", "other-token-2")).Outcome);
        Assert.Contains(_host.Log.Entries, entry => HasEvent(entry, ReusedEvent));
        Assert.DoesNotContain(_host.Log.Entries, entry => HasEvent(entry, ReusedInGraceEvent));
    }

    /// <summary>
    /// Проверяет, что повтор токена, заменённого не раньше окна терпимости (ровно 30 секунд назад — ещё внутри),
    /// отклоняется без отзыва остальных токенов: новая пара из первой ротации и другие сеансы продолжают работать, в
    /// журнале своё событие, а не событие кражи.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    public async Task PresentingTokenReplacedWithinGraceWindowIsRefusedWithoutRevokingOtherTokens(int secondsLater)
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "laptop-token");
        await _host.StoreRefreshTokenAsync(user.Id, "phone-token");
        await _host.RotateRefreshTokenAsync("laptop-token", "laptop-token-2");
        _host.Time.Advance(TimeSpan.FromSeconds(secondsLater));

        var replay = await _host.RotateRefreshTokenAsync("laptop-token", "laptop-token-retry");

        Assert.Equal(ScenarioOutcome.Denied, replay.Outcome);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, replay.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("laptop-token-retry", "x-1")).Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("laptop-token-2", "laptop-token-3")).Outcome);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("phone-token", "phone-token-2")).Outcome);
        Assert.Contains(_host.Log.Entries, entry => HasEvent(entry, ReusedInGraceEvent));
        Assert.DoesNotContain(_host.Log.Entries, entry => HasEvent(entry, ReusedEvent));
    }

    /// <summary>Проверяет, что окно терпимости задаётся настройкой «Coordination:RefreshTokenReuseGrace».</summary>
    [Fact]
    public async Task GraceWindowIsReadFromSettings()
    {
        await using var host = await CoordinationTestHost.StartAsync(
            database, settings: new Dictionary<string, string?> { ["Coordination:RefreshTokenReuseGrace"] = "00:00:05" });
        var user = await host.RegisterAsync("EMP001");
        await host.StoreRefreshTokenAsync(user.Id, "laptop-token");
        await host.RotateRefreshTokenAsync("laptop-token", "laptop-token-2");
        host.Time.Advance(TimeSpan.FromSeconds(6));

        await host.RotateRefreshTokenAsync("laptop-token", "stolen-token");

        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await host.RotateRefreshTokenAsync("laptop-token-2", "x-1")).Error?.Code);
        Assert.Contains(host.Log.Entries, entry => HasEvent(entry, ReusedEvent));
    }

    /// <summary>Проверяет, что отзыв токена делает его недействительным, а повторный отзыв безопасен.</summary>
    [Fact]
    public async Task RevokingTokenTwiceIsSafe()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");

        await RevokeAsync("token-1");
        await RevokeAsync("token-1");

        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("token-1", "token-2")).Error?.Code);
    }

    /// <summary>Проверяет, что отзыв неизвестного токена ничего не делает и не падает.</summary>
    [Fact]
    public async Task RevokingUnknownTokenDoesNothing()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");

        await RevokeAsync("no-such-token");

        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("token-1", "token-2")).Outcome);
    }

    /// <summary>Проверяет, что выход отзывает свой refresh-токен.</summary>
    [Fact]
    public async Task LoggingOutRevokesOwnToken()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");

        await LogoutAsync(user.Id, "token-1");

        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("token-1", "token-2")).Error?.Code);
    }

    /// <summary>
    /// Проверяет, что выход без вошедшего пользователя (access-токен истёк или не передан) отзывает refresh-токен и
    /// push-подписку устройства его владельца, а другое устройство владельца остаётся.
    /// </summary>
    [Fact]
    public async Task LoggingOutWithoutCallerRevokesTokenAndDeviceOfTokenOwner()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");
        await _host.StoreRefreshTokenAsync(user.Id, "token-2");
        var phone = await _host.AddPushSubscriptionAsync(user.Id);
        var laptop = await _host.AddPushSubscriptionAsync(user.Id);

        await LogoutAsync(userId: null, "token-1", phone);
        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("token-1", "token-1b")).Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("token-2", "token-2b")).Outcome);
        Assert.Equal(laptop, Assert.Single(_host.Pushes.Pushes).Endpoint);
    }

    /// <summary>
    /// Проверяет, что уже отозванный или заменённый токен без вошедшего пользователя ничего не отзывает: старый токен
    /// не даёт права отписать устройство владельца.
    /// </summary>
    [Fact]
    public async Task LoggingOutWithDeadTokenWithoutCallerRevokesNothing()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");
        await _host.RotateRefreshTokenAsync("token-1", "token-2");
        var phone = await _host.AddPushSubscriptionAsync(user.Id);

        await LogoutAsync(userId: null, "token-1", phone);
        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(phone, Assert.Single(_host.Pushes.Pushes).Endpoint);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("token-2", "token-3")).Outcome);
    }

    /// <summary>
    /// Проверяет, что выход вошедшего пользователя с чужим токеном ничего не отзывает: ни чужой токен, ни подписку
    /// владельца токена, ни свою.
    /// </summary>
    [Fact]
    public async Task LoggingOutWithForeignTokenRevokesNothing()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await _host.StoreRefreshTokenAsync(other.Id, "other-token");
        var own = await _host.AddPushSubscriptionAsync(user.Id);
        var foreign = await _host.AddPushSubscriptionAsync(other.Id);

        await LogoutAsync(user.Id, "other-token", foreign);
        await LogoutAsync(user.Id, "other-token", own);
        await _host.OfferExtensionsAsync(user.Id, other.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("other-token", "other-token-2")).Outcome);
        Assert.Equal([own, foreign], _host.Pushes.Pushes.Select(p => p.Endpoint));
    }

    /// <summary>
    /// Проверяет, что выход с неизвестным токеном завершается успешно и ничего не отзывает, если пользователь не
    /// вошёл: по такому токену владельца не узнать.
    /// </summary>
    [Fact]
    public async Task LoggingOutWithUnknownTokenSucceedsAndRevokesNothing()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");
        var phone = await _host.AddPushSubscriptionAsync(user.Id);

        await LogoutAsync(user.Id, "no-such-token");
        await LogoutAsync(userId: null, "no-such-token", phone);
        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("token-1", "token-2")).Outcome);
        Assert.Equal(phone, Assert.Single(_host.Pushes.Pushes).Endpoint);
    }

    /// <summary>Проверяет, что выход с адресом доставки отписывает это устройство, а другое остаётся.</summary>
    [Fact]
    public async Task LogoutWithEndpointRevokesThisDevice()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");
        var phone = await _host.AddPushSubscriptionAsync(user.Id);
        var laptop = await _host.AddPushSubscriptionAsync(user.Id);

        await LogoutAsync(user.Id, "token-1", phone);
        await _host.OfferExtensionAsync(user.Id);

        Assert.Equal(laptop, Assert.Single(_host.Pushes.Pushes).Endpoint);
    }

    /// <summary>Проверяет, что выход без адреса доставки и выход с чужим адресом подписок не трогают.</summary>
    [Fact]
    public async Task LogoutWithoutOwnEndpointLeavesSubscriptions()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");
        await _host.StoreRefreshTokenAsync(user.Id, "token-2");
        var own = await _host.AddPushSubscriptionAsync(user.Id);
        var foreign = await _host.AddPushSubscriptionAsync(other.Id);

        await LogoutAsync(user.Id, "token-1", pushEndpoint: null);
        await LogoutAsync(user.Id, "token-2", foreign);
        await _host.OfferExtensionsAsync(user.Id, other.Id);

        Assert.Equal([own, foreign], _host.Pushes.Pushes.Select(p => p.Endpoint));
    }

    /// <summary>Проверяет, что текущая роль пользователя берётся из его учётной записи.</summary>
    [Theory]
    [InlineData("EMP001", UserRole.Employee)]
    [InlineData("ADM001", UserRole.Admin)]
    public async Task CurrentRoleOfRegisteredUserIsTheirRole(string employeeId, UserRole expected)
    {
        var user = await _host.RegisterAsync(employeeId);

        var role = await _host.CallAsync<ISessionCoordinator, UserRole?>(
            sessions => sessions.GetCurrentRoleAsync(user.Id, CancellationToken.None));

        Assert.Equal(expected, role);
    }

    /// <summary>Проверяет, что у несуществующего пользователя текущей роли нет.</summary>
    [Fact]
    public async Task CurrentRoleOfMissingUserIsEmpty()
    {
        var role = await _host.CallAsync<ISessionCoordinator, UserRole?>(
            sessions => sessions.GetCurrentRoleAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Null(role);
    }

    private Task RevokeAsync(string refreshToken) =>
        _host.CallAsync<ISessionCoordinator>(
            sessions => sessions.RevokeRefreshTokenAsync(refreshToken, CancellationToken.None));

    private const string ReusedEvent = "sessions.replaced-token-reused";
    private const string ReusedInGraceEvent = "sessions.replaced-token-reused-in-grace";

    private static bool HasEvent(RecordedLogEntry entry, string eventCode) =>
        Equals(entry.Properties.GetValueOrDefault("EventCode"), eventCode);

    private Task LogoutAsync(Guid? userId, string refreshToken, string? pushEndpoint = null) =>
        _host.CallAsync<ISessionCoordinator>(
            sessions => sessions.LogoutAsync(userId, refreshToken, pushEndpoint, CancellationToken.None));
}
