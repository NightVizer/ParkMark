using Microsoft.EntityFrameworkCore;
using Npgsql;
using ParkMark.DataAccess;
using Testcontainers.PostgreSql;

namespace ParkMark.Coordination.Tests.Infrastructure;

/// <summary>
/// Один PostgreSQL в Docker на прогон тестов: шаблонная база с накатанными миграциями, из которой каждый тест
/// получает свою чистую базу.
/// </summary>
public sealed class PostgresDatabase : IAsyncLifetime
{
    private const string TemplateDatabase = "parkmark_template";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>Поднимает контейнер и накатывает миграции слоя доступа к БД на шаблонную базу.</summary>
    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await ExecuteAsync($"CREATE DATABASE {TemplateDatabase}");

        var options = new DbContextOptionsBuilder<ParkMarkDbContext>()
            .UseNpgsql(ConnectionStringFor(TemplateDatabase))
            .Options;
        await using (var context = new ParkMarkDbContext(options))
            await context.Database.MigrateAsync();

        // Шаблон нельзя копировать, пока к нему открыты соединения из пула.
        NpgsqlConnection.ClearAllPools();
    }

    /// <summary>Создаёт копию шаблонной базы для одного теста и возвращает строку подключения к ней.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = "t_" + Guid.NewGuid().ToString("N");
        await ExecuteAsync($"CREATE DATABASE {name} TEMPLATE {TemplateDatabase}");
        return ConnectionStringFor(name);
    }

    /// <summary>Останавливает контейнер.</summary>
    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    private string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = database }.ConnectionString;

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

/// <summary>Общий PostgreSQL для всех тестов координации.</summary>
[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresDatabase>
{
    /// <summary>Имя коллекции тестов с общей базой.</summary>
    public const string Name = "PostgreSQL";
}
