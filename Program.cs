using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderEkat.Api.Application;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api;

public class Program
{
    public static async Task Main(string[] args)
    {
        var isImport = args.Length > 0 && args[0] == "import";
        var isPhotoImport = args.Length > 0 && args[0] == "import-photos";
        var options = new WebApplicationOptions
        {
            Args = isImport || isPhotoImport ? [] : args,
            ContentRootPath = AppContext.BaseDirectory
        };
        var builder = WebApplication.CreateBuilder(options);

        builder.Configuration
            .AddJsonFile("shortlinks.json", optional: true, reloadOnChange: true)
            .AddJsonFile("/opt/underekat/config/shortlinks.json", optional: true, reloadOnChange: true);

        builder
            .Services.AddControllersWithViews()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(
                    new JsonStringEnumConverter(
                        JsonNamingPolicy.SnakeCaseLower,
                        allowIntegerValues: false
                    )
                );
            });
        builder.Services.AddOpenApi();
        builder.Services.AddApiRequestSecurity(builder.Environment);
        builder.Services.AddDbContext<UnderEkatDbContext>(options =>
        {
            var connectionString =
                builder.Configuration.GetConnectionString("Postgres")
                ?? throw new InvalidOperationException("Не настроено подключение к PostgreSQL");
            options.UseNpgsql(connectionString);
        });
        // Infrastructure
        builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        builder.Services.AddScoped<IPlaceReadSource, EfPlaceReadSource>();
        builder.Services.AddScoped<IPlaceRepository, EfPlaceRepository>();
        builder.Services.AddScoped<ICollectionRepository, EfCollectionRepository>();
        builder.Services.AddScoped<IFavoritePlaceRepository, EfFavoritePlaceRepository>();
        builder.Services.AddScoped<IPlaceCheckRepository, EfPlaceCheckRepository>();
        builder.Services.AddScoped<IUserRepository, EfUserRepository>();
        builder.Services.AddScoped<IUserSessionRepository, EfUserSessionRepository>();
        builder.Services.AddScoped<IFeedbackRepository, EfFeedbackRepository>();
        builder.Services.AddScoped<IProductEventRecorder, EfProductEventRecorder>();

        // Application
        builder.Services.AddSingleton<IPasswordHasher<string>, PasswordHasher<string>>();
        builder.Services.AddScoped<PublicReadService>();
        builder.Services.AddScoped<PlaceService>();
        builder.Services.AddScoped<CollectionService>();
        builder.Services.AddScoped<SavedCollectionService>();
        builder.Services.AddScoped<FavoritePlaceService>();
        builder.Services.AddScoped<PlaceCheckService>();
        builder.Services.AddScoped<IPlacePhotoService, PlacePhotoService>();
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddScoped<FeedbackService>();
        builder.Services.AddScoped<ProductEventService>();

        // Импорт данных
        builder.Services.AddScoped<PlaceImporter>();
        builder.Services.AddScoped<PlacePhotoImporter>();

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
            catch (Exception exception)
                when (exception is NpgsqlException or InvalidOperationException)
            {
                Console.Error.WriteLine("Не удалось применить миграции к БД");
                Environment.ExitCode = 1;
            }
            return;
        }

        if (isImport)
        {
            var flags = args.Skip(2).ToArray();
            if (
                args.Length < 2
                || args[1].StartsWith("--", StringComparison.Ordinal)
                || flags.Any(flag => flag != "--dry-run" && flag != "--upsert")
                || flags.Distinct().Count() != flags.Length
            )
            {
                Console.Error.WriteLine("Формат import places.json [--upsert] [--dry-run]");
                Environment.ExitCode = 1;
                return;
            }

            await ImportPlacesAsync(
                app.Services,
                args[1],
                flags.Contains("--dry-run"),
                flags.Contains("--upsert")
            );

            return;
        }

        if (isPhotoImport)
        {
            if (
                args.Length < 2
                || args.Length > 3
                || args[1].StartsWith("--", StringComparison.Ordinal)
                || (args.Length == 3 && args[2] != "--dry-run")
            )
            {
                Console.Error.WriteLine("Формат import-photos каталог [--dry-run]");
                Environment.ExitCode = 1;
                return;
            }

            await ImportPhotosAsync(app.Services, args[1], args.Length == 3);
            return;
        }

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/openapi/v1.json", "UnderEkat API v1");
                options.ConfigureCsrfToken();
            });
        }

        app.UseForwardedHeaders();

        if (app.Environment.IsDevelopment())
        {
            app.UseHttpsRedirection();
        }

        app.UseDefaultFiles();
        app.UseStaticFiles(
            new StaticFileOptions
            {
                OnPrepareResponse = context =>
                {
                    if (Path.GetExtension(context.File.Name) is ".html" or ".js" or ".css")
                        context.Context.Response.Headers.CacheControl = "no-cache";
                },
            }
        );

        app.UseCors("LocalFrontend");
        app.UseRateLimiter();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();

        app.MapFallback(async context =>
        {
            var path = context.Request.Path;
            if (path.StartsWithSegments("/api")
                || path.Equals("/dev/null", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            if (path == "/" || path.Equals("/index.html", StringComparison.OrdinalIgnoreCase))
            {
                var indexFile = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
                if (indexFile.Exists && indexFile.PhysicalPath is not null)
                {
                    context.Response.ContentType = "text/html; charset=utf-8";
                    context.Response.Headers.CacheControl = "no-cache";
                    await context.Response.SendFileAsync(indexFile.PhysicalPath);
                    return;
                }

                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            context.Response.Redirect("/");
        });

        app.Run();
    }

    private static async Task ImportPhotosAsync(
        IServiceProvider services,
        string directory,
        bool dryRun
    )
    {
        await using var scope = services.CreateAsyncScope();
        try
        {
            var importer = scope.ServiceProvider.GetRequiredService<PlacePhotoImporter>();
            var errors = await importer.ImportAsync(directory, dryRun, CancellationToken.None);
            Environment.ExitCode = errors == 0 ? 0 : 1;
        }
        catch (Exception exception)
            when (exception
                      is IOException
                      or UnauthorizedAccessException
                      or NpgsqlException
                      or DbUpdateException
                 )
        {
            Console.Error.WriteLine($"Не удалось завершить импорт фото: {exception.Message}");
            Environment.ExitCode = 1;
        }
    }

    /// <summary>
    /// Проверяет или импортирует места из файла и выводит результат
    /// </summary>
    private static async Task ImportPlacesAsync(
        IServiceProvider services,
        string filePath,
        bool dryRun,
        bool upsert
    )
    {
        await using var scope = services.CreateAsyncScope();
        try
        {
            var importer = scope.ServiceProvider.GetRequiredService<PlaceImporter>();
            var result = await importer.ImportAsync(filePath, dryRun, upsert);
            Console.WriteLine(
                dryRun
                    ? $"К добавлению мест: {result.AddedPlaces}"
                    : $"Добавлено мест: {result.AddedPlaces}"
            );
            Console.WriteLine(
                dryRun
                    ? $"К добавлению подборок: {result.AddedCollections}"
                    : $"Добавлено подборок: {result.AddedCollections}"
            );
            if (upsert)
            {
                Console.WriteLine(
                    dryRun
                        ? $"К обновлению мест: {result.UpdatedPlaces.Count}"
                        : $"Обновлено мест: {result.UpdatedPlaces.Count}"
                );
                foreach (var place in result.UpdatedPlaces)
                    Console.WriteLine($"- {place}");
            }
            Console.WriteLine(
                upsert
                    ? $"Без изменений: {result.SkippedPlaces}"
                    : $"Уже есть мест: {result.SkippedPlaces}"
            );
            if (dryRun)
                Console.WriteLine("База данных не изменена");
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
                _ => null,
            };

            if (message is null)
                throw;

            Console.Error.WriteLine(message);
            Environment.ExitCode = 1;
        }
    }
}