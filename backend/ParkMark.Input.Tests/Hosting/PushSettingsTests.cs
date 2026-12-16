using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Hosting;

/// <summary>Открытый ключ VAPID: берётся из настроек, без него приложение не стартует.</summary>
public sealed class PushSettingsTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    private const string PublicKeyPath = "/api/v1/push/public-key";

    /// <summary>Открытый ключ — <c>200</c> с ключом из настроек <c>Push:VapidPublicKey</c>.</summary>
    [Fact]
    public async Task PublicKeyComesFromSettings()
    {
        using var client = application.CreateAuthorizedClient();

        using var response = await client.GetAsync(PublicKeyPath);

        var body = (await response.ReadJsonAsync(HttpStatusCode.OK)).AsObject();
        Assert.Equal(["publicKey"], body.Select(property => property.Key));
        Assert.Equal(TestSettings.VapidPublicKey, body["publicKey"]!.GetValue<string>());
    }

    /// <summary>Открытый ключ без access-токена — <c>401 unauthenticated</c>.</summary>
    [Fact]
    public async Task PublicKeyWithoutTokenIsUnauthenticated()
    {
        using var client = application.CreateClient();

        using var response = await client.GetAsync(PublicKeyPath);

        await ApiProblemAssert.ReadAsync(response, HttpStatusCode.Unauthorized, "unauthenticated");
    }

    /// <summary>Без открытого ключа VAPID или с пустым ключом приложение не стартует; ошибка называет настройку.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ApplicationDoesNotStartWithoutPublicKey(string publicKey)
    {
        await using var app = application.WithWebHostBuilder(builder => builder.UseSetting("Push:VapidPublicKey", publicKey));

        var error = Record.Exception(() => app.CreateClient());

        Assert.NotNull(error);
        Assert.Contains("Push:VapidPublicKey", Flatten(error));
    }

    private static string Flatten(Exception error) =>
        error.InnerException is null ? error.Message : $"{error.Message} {Flatten(error.InnerException)}";
}
