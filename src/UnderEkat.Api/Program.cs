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
        var options = new WebApplicationOptions
        {
            Args = args,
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
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ApiExceptionHandler>();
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

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/openapi/v1.json", "UnderEkat API v1");
                options.ConfigureCsrfToken();
            });
        }

        app.UseExceptionHandler();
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
}
