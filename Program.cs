using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderEkat.Api.Application;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddControllers().AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.Converters.Add(
                new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
        });
        builder.Services.AddOpenApi();
        // builder.Services.Configure<ForwardedHeadersOptions>(options =>
        // {
        //     options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        //     options.ForwardLimit = 1;
        //     options.KnownIPNetworks.Clear();
        //     options.KnownProxies.Clear();
        //     options.KnownProxies.Add(IPAddress.Loopback);
        // });
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("LocalFrontend", policy =>
                policy.WithOrigins("http://localhost:18080")
                    .WithMethods("GET", "POST")
                    .WithHeaders("Content-Type")
                    .AllowCredentials());
        });
        builder.Services.AddDbContext<UnderEkatDbContext>(options =>
        {
            var connectionString = builder.Configuration.GetConnectionString("Postgres")
                ?? throw new InvalidOperationException("Не настроено подключение к PostgreSQL");
            options.UseNpgsql(connectionString);
        });
        builder.Services.AddScoped<IPlaceReadSource, EfPlaceReadSource>();
        builder.Services.AddScoped<PublicReadService>();
        builder.Services.AddScoped<PlaceImporter>();
        builder.Services.AddScoped<IUserRepository, EfUserRepository>();
        builder.Services.AddScoped<IPasswordHasher<string>, PasswordHasher<string>>();
        builder.Services.AddScoped<IUserSessionRepository, EfUserSessionRepository>();
        builder.Services.AddScoped<AuthService>();

        var app = builder.Build();

        if (args.Length > 0 && args[0] == "migrate")
        {
            if (args.Length != 1)
            {
                Console.Error.WriteLine("Формат: migrate");
                Environment.ExitCode = 1;
                return;
            }

            await using var scope = app.Services.CreateAsyncScope();
            try
            {
                var db = scope.ServiceProvider.GetRequiredService<UnderEkatDbContext>();
                await db.Database.MigrateAsync();
                Console.WriteLine("Миграции применены");
            }
            catch (Exception exception) when (exception is NpgsqlException or InvalidOperationException)
            {
                Console.Error.WriteLine("Не удалось применить миграции к БД");
                Environment.ExitCode = 1;
            }
            return;
        }

        if (args.Length > 0 && args[0] == "import")
        {
            if (args.Length != 2)
            {
                Console.Error.WriteLine("Формат: import places.json");
                Environment.ExitCode = 1;
                return;
            }

            await ImportPlacesAsync(app.Services, args[1]);

            return;
        }

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/openapi/v1.json", "UnderEkat API v1");
            });
        }

        // app.UseForwardedHeaders();

        if (app.Environment.IsDevelopment())
        {
            app.UseHttpsRedirection();
        }

        app.UseDefaultFiles();
        app.UseStaticFiles();

        app.UseCors("LocalFrontend");

        app.UseAuthorization();

        app.MapControllers();

        app.Run();
    }

    /// <summary>
    /// Выполняет импорт и выводит возможные ошибки без запуска веб-сервера
    /// </summary>
    private static async Task ImportPlacesAsync(IServiceProvider services, string filePath)
    {
        await using var scope = services.CreateAsyncScope();
        try
        {
            var importer = scope.ServiceProvider.GetRequiredService<PlaceImporter>();
            var added = await importer.ImportAsync(filePath);
            Console.WriteLine($"Добавлено мест: {added}");
        }
        catch (Exception exception)
        {
            var message = exception switch
            {
                IOException => "Не удалось прочитать файл для импорта",
                UnauthorizedAccessException => "Недостаточно прав для импорта",
                JsonException => "Неверный формат JSON для импорта",
                DbUpdateException => "Не удалось сохранить данные импорта в БД",
                NpgsqlException => "Не удалось выполнить запрос к БД",
                ArgumentException or InvalidOperationException => exception.Message,
                _ => null
            };

            if (message is null)
                throw;

            Console.Error.WriteLine(message);
            Environment.ExitCode = 1;
        }
    }
}
