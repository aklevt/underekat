using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Configuration;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService auth;
    private readonly IHostEnvironment environment;

    public AuthController(AuthService auth, IHostEnvironment environment)
    {
        this.auth = auth;
        this.environment = environment;
    }

    [HttpGet("csrf")]
    [EndpointSummary("Получить CSRF-токен для запросов POST/PUT/PATCH/DELETE")]
    [ProducesResponseType<CsrfTokenResponse>(StatusCodes.Status200OK)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<CsrfTokenResponse> GetCsrfToken([FromServices] IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new CsrfTokenResponse { Token = tokens.RequestToken! });
    }

    [HttpPost("register")]
    [EnableRateLimiting(SecurityExtensions.RegisterRateLimitPolicy)]
    [EndpointSummary("Создать аккаунт")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> Register(RegisterRequest request)
    {
        try
        {
            var user = await auth.RegisterAsync(request.Login, request.Password);
            var response = new UserResponse { Id = user.Id, Login = user.Login };

            return StatusCode(StatusCodes.Status201Created, response);
        }
        catch (LoginAlreadyTakenException exception)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: exception.Message);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Неверные данные регистрации", detail: exception.Message);
        }
    }

    [HttpPost("login")]
    [EnableRateLimiting(SecurityExtensions.LoginRateLimitPolicy)]
    [EndpointSummary("Войти в аккаунт")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        try
        {
            var result = await auth.LoginAsync(request.Login, request.Password);
            Response.Cookies.Append(SessionAuthenticationHandler.CookieName, result.Token, new CookieOptions
            {
                HttpOnly = true,
                Secure = !environment.IsDevelopment(),
                SameSite = SameSiteMode.Lax,
                Path = "/",
                Expires = new DateTimeOffset(result.ExpiresAt)
            });

            return NoContent();
        }
        catch (InvalidCredentialsException exception)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: exception.Message);
        }
    }

    [HttpGet("me")]
    [EndpointSummary("Получить текущего пользователя")]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<CurrentUserResponse>> GetCurrentUser()
    {
        var token = Request.Cookies[SessionAuthenticationHandler.CookieName];
        var user = await auth.GetCurrentUserAsync(token);
        if (user == null)
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Нет действующей сессии");

        return Ok(new CurrentUserResponse { Id = user.Id, Login = user.Login, Role = user.Role });
    }

    [HttpPost("logout")]
    [EndpointSummary("Выйти из аккаунта")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Logout()
    {
        var token = Request.Cookies[SessionAuthenticationHandler.CookieName];
        await auth.LogoutAsync(token);

        Response.Cookies.Delete(SessionAuthenticationHandler.CookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = !environment.IsDevelopment(),
            SameSite = SameSiteMode.Lax,
            Path = "/"
        });

        return NoContent();
    }
}
