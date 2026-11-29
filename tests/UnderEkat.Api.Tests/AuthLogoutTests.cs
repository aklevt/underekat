using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Controllers;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests;

public class AuthLogoutTests
{
    [Test]
    public async Task test_Logout_CurrentSession()
    {
        var userId = Guid.NewGuid();
        var first = new UserSession(userId, SessionToken.Hash("first-token"), DateTime.UtcNow.AddDays(7));
        var second = new UserSession(userId, SessionToken.Hash("second-token"), DateTime.UtcNow.AddDays(7));
        var sessions = new TestSessionRepository { Sessions = [first, second] };
        var controller = CreateController(sessions, "first-token");

        var result = await controller.Logout();

        Assert.That(result, Is.TypeOf<NoContentResult>());
        Assert.That(first.IsActive(DateTime.UtcNow), Is.False);
        Assert.That(second.IsActive(DateTime.UtcNow), Is.True);
        Assert.That(sessions.SaveCount, Is.EqualTo(1));
        var cookie = SetCookieHeaderValue.Parse(controller.Response.Headers.SetCookie.Single()!);
        Assert.That(cookie.Name.ToString(), Is.EqualTo("underekat_session"));
        Assert.That(cookie.Value.ToString(), Is.Empty);
        Assert.That(cookie.Expires, Is.LessThan(DateTimeOffset.UtcNow));

        var currentUser = await controller.GetCurrentUser();
        Assert.That(((ObjectResult)currentUser.Result!).StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));

        var terminatedAt = first.TerminatedAt;
        var repeated = await controller.Logout();
        Assert.That(repeated, Is.TypeOf<NoContentResult>());
        Assert.That(first.TerminatedAt, Is.EqualTo(terminatedAt));
        Assert.That(sessions.SaveCount, Is.EqualTo(1));
    }

    [TestCase(null)]
    [TestCase("unknown-token")]
    public async Task test_Logout_NoSession(string? token)
    {
        var sessions = new TestSessionRepository();
        var controller = CreateController(sessions, token);

        var result = await controller.Logout();

        Assert.That(result, Is.TypeOf<NoContentResult>());
        Assert.That(sessions.SaveCount, Is.Zero);
        Assert.That(controller.Response.Headers.SetCookie, Is.Not.Empty);
    }

    [Test]
    public void test_Logout_SaveFailure()
    {
        var session = new UserSession(Guid.NewGuid(), SessionToken.Hash("test-token"), DateTime.UtcNow.AddDays(7));
        var sessions = new TestSessionRepository { Sessions = [session], FailOnSave = true };
        var controller = CreateController(sessions, "test-token");

        Assert.ThrowsAsync<InvalidOperationException>(() => controller.Logout());

        Assert.That(controller.Response.Headers.SetCookie, Is.Empty);
    }

    private static AuthController CreateController(IUserSessionRepository sessions, string? token)
    {
        var auth = new AuthService(new UnusedUserRepository(), sessions, new PasswordHasher<string>());
        var context = new DefaultHttpContext();
        if (token != null)
            context.Request.Headers.Cookie = $"underekat_session={token}";

        return new AuthController(auth, new TestHostEnvironment())
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
    }

    private class TestSessionRepository : IUserSessionRepository
    {
        public UserSession[] Sessions { get; init; } = [];
        public int SaveCount { get; private set; }
        public bool FailOnSave { get; init; }

        public Task<UserSession?> FindByTokenHashAsync(string tokenHash) =>
            Task.FromResult(Sessions.SingleOrDefault(session => session.TokenHash == tokenHash));

        public Task SaveChangesAsync()
        {
            if (FailOnSave)
                throw new InvalidOperationException("Не удалось сохранить сессию");

            SaveCount++;
            return Task.CompletedTask;
        }

        public Task AddAsync(UserSession session) => throw new NotSupportedException();
    }

    private class UnusedUserRepository : IUserRepository
    {
        public Task<User?> FindByIdAsync(Guid id) => throw new NotSupportedException();
        public Task<User?> FindByLoginAsync(string normalizedLogin) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(string normalizedLogin) => throw new NotSupportedException();
        public Task AddAsync(User user) => throw new NotSupportedException();
    }
}
