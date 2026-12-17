using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using ParkMark.Input.Tests.Infrastructure;

namespace ParkMark.Input.Tests.Contract;

/// <summary>
/// Защита HTTP-контракта: документ OpenAPI совпадает с эталоном. Намеренное изменение контракта обновляет эталон
/// явно: прогон с переменной окружения <c>UPDATE_OPENAPI_SNAPSHOT=1</c> перезаписывает файл, а разницу видно в git.
/// </summary>
public sealed class OpenApiSnapshotTests(ContractApplication application) : IClassFixture<ContractApplication>
{
    private const string SnapshotFile = "openapi-v1.json";

    /// <summary>Документ OpenAPI совпадает с эталоном.</summary>
    [Fact]
    public async Task OpenApiDocumentMatchesTheSnapshot()
    {
        using var client = application.CreateClient();
        var actual = JsonNode.Parse(await client.GetStringAsync("/openapi/v1.json"))!;
        var path = SnapshotPath();

        if (Environment.GetEnvironmentVariable("UPDATE_OPENAPI_SNAPSHOT") == "1")
        {
            await File.WriteAllTextAsync(path, actual.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            return;
        }

        var expected = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        Assert.True(
            JsonNode.DeepEquals(expected, actual),
            "Документ OpenAPI отличается от эталона Contract/openapi-v1.json. Если изменение намеренное, " +
            "обновите эталон: UPDATE_OPENAPI_SNAPSHOT=1 dotnet test --filter OpenApiDocumentMatchesTheSnapshot.");
    }

    private static string SnapshotPath([CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, SnapshotFile);
}
