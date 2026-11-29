using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Controllers;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests;

public class AuthLoginControllerTests
{
    [Test]
    public async Task test_Login_SetsCookie()
    {
        var sessions = new TestSessionRepository();
        var controller = CreateController(sessions);

        var result = await controller.Login(new LoginRequest
        {
            Login = "username", Password = "sample password"
        });

        Assert.That(result, Is.TypeOf<NoContentResult>());
        var header = controller.Response.Headers.SetCookie.Single()!;
        var cookie = SetCookieHeaderValue.Parse(header);
        Assert.That(cookie.Name.ToString(), Is.EqualTo("underekat_session"));
        Assert.That(cookie.HttpOnly, Is.True);
        Assert.That(cookie.Expires!.Value.UtcDateTime,
            Is.EqualTo(sessions.SavedSession!.ExpiresAt).Within(TimeSpan.FromSeconds(1)));
        Assert.That(SessionToken.Hash(cookie.Value.ToString()), Is.EqualTo(sessions.SavedSession.TokenHash));
    }

    [TestCase("missing", "sample password")]
    [TestCase("username", "wrong password")]
    public async Task test_Login_InvalidCredentials(string login, string password)
    {
        var sessions = new TestSessionRepository();
        var controller = CreateController(sessions);

        var result = await controller.Login(new LoginRequest { Login = login, Password = password });

        var response = (ObjectResult)result;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
        Assert.That(((ProblemDetails)response.Value!).Title, Is.EqualTo("Неверный логин или пароль"));
        Assert.That(controller.Response.Headers.SetCookie, Is.Empty);
        Assert.That(sessions.SavedSession, Is.Null);
    }

    [Test]
    public void test_Login_SaveFailure_NoCookie()
    {
        var sessions = new TestSessionRepository { FailOnSave = true };
        var controller = CreateController(sessions);

        Assert.ThrowsAsync<InvalidOperationException>(() => controller.Login(new LoginRequest
        {
            Login = "username", Password = "sample password"
        }));

        Assert.That(controller.Response.Headers.SetCookie, Is.Empty);
    }

    private static AuthController CreateController(IUserSessionRepository sessions)
    {
        var hasher = new PasswordHasher<string>();
        var user = new User("username", hasher.HashPassword("username", "sample password"));
        var auth = new AuthService(new TestUserRepository(user), sessions, hasher);
        return new AuthController(auth, new TestHostEnvironment())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    private class TestUserRepository : IUserRepository
    {
        public Task<User?> FindByIdAsync(Guid id) => throw new NotSupportedException();

        private readonly User user;

        public TestUserRepository(User user)
        {
            this.user = user;
        }

        public Task<User?> FindByLoginAsync(string normalizedLogin) =>
            Task.FromResult<User?>(user.NormalizedLogin == normalizedLogin ? user : null);

        public Task<bool> ExistsAsync(string normalizedLogin) => throw new NotSupportedException();
        public Task AddAsync(User newUser) => throw new NotSupportedException();
    }

    private class TestSessionRepository : IUserSessionRepository
    {
        public Task SaveChangesAsync() => throw new NotSupportedException();

        public Task<UserSession?> FindByTokenHashAsync(string tokenHash) => throw new NotSupportedException();

        public UserSession? SavedSession { get; private set; }
        public bool FailOnSave { get; init; }

        public Task AddAsync(UserSession session)
        {
            if (FailOnSave)
                throw new InvalidOperationException("Не удалось сохранить сессию");

            SavedSession = session;
            return Task.CompletedTask;
        }
    }
}
