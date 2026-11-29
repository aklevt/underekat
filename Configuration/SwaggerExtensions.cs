using Swashbuckle.AspNetCore.SwaggerUI;

namespace UnderEkat.Api.Configuration;

public static class SwaggerExtensions
{
    /// <summary>
    /// Добавляет CSRF-токен к POST/PUT/PATCH/DELETE из Swagger
    /// </summary>
    public static void ConfigureCsrfToken(this SwaggerUIOptions options)
    {
        options.UseRequestInterceptor(
            """
            function (request) {
                const url = new URL(request.url, window.location.origin);
                const method = (request.method || "GET").toUpperCase();
                if (url.origin === window.location.origin &&
                    url.pathname.startsWith("/api/v1/") &&
                    ["POST", "PUT", "PATCH", "DELETE"].includes(method)) {
                    return fetch("/api/v1/auth/csrf", { credentials: "same-origin" })
                        .then(response => {
                            if (!response.ok) {
                                throw new Error("Не удалось получить CSRF-токен");
                            }
                            return response.json();
                        })
                        .then(data => {
                            request.headers["X-CSRF-TOKEN"] = data.token;
                            return request;
                        });
                }
                return request;
            }
            """);
    }
}
