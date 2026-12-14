using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace UnderEkat.Api.Tests.TestSupport;

/// <summary>
/// Фабрика приложения для интеграционных тестов на контейнерной PostgreSQL
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public ApiFactory(string connectionString)
    {
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = ConnectionString
            });
        });
    }

    /// <summary>
    /// Возвращает клиент с сохранением cookie и без автоматических редиректов
    /// </summary>
    public HttpClient CreateCookiedClient()
    {
        var options = new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
            BaseAddress = Server.BaseAddress
        };
        return CreateClient(options);
    }
}