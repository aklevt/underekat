using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Controllers;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests;

public class AuthCurrentUserTests
{
    [Test]
    public async Task test_GetCurrentUser_ActiveSession()
    {
        var user = new User("Username", "test-password-hash");
        var token = SessionToken.Create();
        var session = new UserSession(user.Id, SessionToken.Hash(token), DateTime.UtcNow.AddDays(7));
        var controller = CreateController(user, session, token);

        var result = await controller.GetCurrentUser();

        var response = (OkObjectResult)result.Result!;
        var body = (UserResponse)response.Value!;
        Assert.That(body.Id, Is.EqualTo(user.Id));
        Assert.That(body.Login, Is.EqualTo(user.Login));
    }

    [TestCase(null, false)]
    [TestCase("unknown-token", false)]
    [TestCase("test-token", true)]
    public async Task test_GetCurrentUser_InvalidSession(string? token, bool terminated)
    {
        var user = new User("username", "test-password-hash");
        var session = new UserSession(user.Id, SessionToken.Hash("test-token"), DateTime.UtcNow.AddDays(7));
        if (terminated)
            session.Terminate();

        var controller = CreateController(user, session, token);

        var result = await controller.GetCurrentUser();

        var response = (ObjectResult)result.Result!;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
    }

    [Test]
    public async Task test_GetCurrentUser_UserMissing()
    {
        var token = SessionToken.Create();
        var session = new UserSession(Guid.NewGuid(), SessionToken.Hash(token), DateTime.UtcNow.AddDays(7));
        var controller = CreateController(null, session, token);

        var result = await controller.GetCurrentUser();

        Assert.That(((ObjectResult)result.Result!).StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
    }

    private static AuthController CreateController(User? user, UserSession session, string? token)
    {
        var auth = new AuthService(new TestUserRepository(user), new TestSessionRepository(session),
            new PasswordHasher<string>());
        var context = new DefaultHttpContext();
        if (token != null)
            context.Request.Headers.Cookie = $"underekat_session={token}";

        return new AuthController(auth, new TestHostEnvironment())
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
    }

    private class TestUserRepository : IUserRepository
    {
        private readonly User? user;

        public TestUserRepository(User? user)
        {
            this.user = user;
        }

        public Task<User?> FindByIdAsync(Guid id) => Task.FromResult(user?.Id == id ? user : null);
        public Task<User?> FindByLoginAsync(string normalizedLogin) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(string normalizedLogin) => throw new NotSupportedException();
        public Task AddAsync(User newUser) => throw new NotSupportedException();
    }

    private class TestSessionRepository : IUserSessionRepository
    {
        public Task SaveChangesAsync() => throw new NotSupportedException();

        private readonly UserSession session;

        public TestSessionRepository(UserSession session)
        {
            this.session = session;
        }

        public Task<UserSession?> FindByTokenHashAsync(string tokenHash) =>
            Task.FromResult<UserSession?>(session.TokenHash == tokenHash ? session : null);

        public Task AddAsync(UserSession newSession) => throw new NotSupportedException();
    }
}
