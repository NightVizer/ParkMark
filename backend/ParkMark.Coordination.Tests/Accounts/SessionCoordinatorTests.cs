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
    /// Проверяет, что повтор уже заменённого токена отклоняется и отзывает все действующие токены пользователя:
    /// отзыв сохраняется вместе с отказом. Токены других пользователей не затрагиваются.
    /// </summary>
    [Fact]
    public async Task PresentingReplacedTokenRevokesAllUserTokensAndIsRefused()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await _host.StoreRefreshTokenAsync(user.Id, "laptop-token");
        await _host.StoreRefreshTokenAsync(user.Id, "phone-token");
        await _host.StoreRefreshTokenAsync(other.Id, "other-token");
        await _host.RotateRefreshTokenAsync("laptop-token", "laptop-token-2");

        var replay = await _host.RotateRefreshTokenAsync("laptop-token", "stolen-token");

        Assert.Equal(ScenarioOutcome.Denied, replay.Outcome);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, replay.Error?.Code);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("laptop-token-2", "x-1")).Error?.Code);
        Assert.Equal(CoordinationErrorCodes.InvalidRefreshToken, (await _host.RotateRefreshTokenAsync("phone-token", "x-2")).Error?.Code);
        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("other-token", "other-token-2")).Outcome);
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

    /// <summary>Проверяет, что выход с чужим токеном его не отзывает.</summary>
    [Fact]
    public async Task LoggingOutWithForeignTokenLeavesItActive()
    {
        var user = await _host.RegisterAsync("EMP001");
        var other = await _host.RegisterAsync("EMP002");
        await _host.StoreRefreshTokenAsync(other.Id, "other-token");

        await LogoutAsync(user.Id, "other-token");

        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("other-token", "other-token-2")).Outcome);
    }

    /// <summary>Проверяет, что выход с неизвестным токеном завершается успешно и ничего не отзывает.</summary>
    [Fact]
    public async Task LoggingOutWithUnknownTokenSucceeds()
    {
        var user = await _host.RegisterAsync("EMP001");
        await _host.StoreRefreshTokenAsync(user.Id, "token-1");

        await LogoutAsync(user.Id, "no-such-token");

        Assert.Equal(ScenarioOutcome.Succeeded, (await _host.RotateRefreshTokenAsync("token-1", "token-2")).Outcome);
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

    private Task LogoutAsync(Guid userId, string refreshToken, string? pushEndpoint = null) =>
        _host.CallAsync<ISessionCoordinator>(
            sessions => sessions.LogoutAsync(userId, refreshToken, pushEndpoint, CancellationToken.None));
}
