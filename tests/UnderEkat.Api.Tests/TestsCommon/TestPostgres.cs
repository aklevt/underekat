using NUnit.Framework;
using Testcontainers.PostgreSql;

namespace UnderEkat.Api.Tests.TestSupport;

/// <summary>
/// Поднимает контейнер PostgreSQL для интеграционных тестов
/// </summary>
public sealed class TestPostgres : IAsyncDisposable
{
    private readonly PostgreSqlContainer container;

    private TestPostgres(PostgreSqlContainer container) => this.container = container;

    public string ConnectionString => container.GetConnectionString();

    public static async Task<TestPostgres> StartAsync()
    {
        var container = new PostgreSqlBuilder("postgres:17")
            .WithDatabase("underekat_test")
            .Build();
        await container.StartAsync();
        return new TestPostgres(container);
    }

    public async ValueTask DisposeAsync() => await container.DisposeAsync();
}