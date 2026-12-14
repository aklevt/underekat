using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests.Auth;

public class AuthCurrentUserTests
{
    [Test]
    public async Task test_GetCurrentUser_ActiveSession()
    {
        var user = new User("Username", "test-password-hash");
        var users = new FakeUserRepository();
        users.Users.Add(user);
        var token = SessionToken.Create();
        var sessions = new FakeUserSessionRepository();
        sessions.Sessions.Add(new UserSession(user.Id, SessionToken.Hash(token), DateTime.UtcNow.AddDays(7)));
        var controller = AuthTestFactory.CreateController(users, sessions, token);

        var result = await controller.GetCurrentUser();

        var response = (OkObjectResult)result.Result!;
        var body = (CurrentUserResponse)response.Value!;
        Assert.That(body.Id, Is.EqualTo(user.Id));
        Assert.That(body.Login, Is.EqualTo(user.Login));
    }

    [TestCase(null)]
    [TestCase("unknown-token")]
    public async Task test_GetCurrentUser_NoValidSession(string? token)
    {
        var user = new User("username", "test-password-hash");
        var users = new FakeUserRepository();
        users.Users.Add(user);
        var sessions = new FakeUserSessionRepository();
        sessions.Sessions.Add(new UserSession(user.Id, SessionToken.Hash("test-token"), DateTime.UtcNow.AddDays(7)));
        var controller = AuthTestFactory.CreateController(users, sessions, token);

        var result = await controller.GetCurrentUser();

        var response = (ObjectResult)result.Result!;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
    }

    [Test]
    public async Task test_GetCurrentUser_TerminatedSession()
    {
        var user = new User("username", "test-password-hash");
        var users = new FakeUserRepository();
        users.Users.Add(user);
        var session = new UserSession(user.Id, SessionToken.Hash("test-token"), DateTime.UtcNow.AddDays(7));
        session.Terminate();
        var sessions = new FakeUserSessionRepository();
        sessions.Sessions.Add(session);
        var controller = AuthTestFactory.CreateController(users, sessions, "test-token");

        var result = await controller.GetCurrentUser();

        var response = (ObjectResult)result.Result!;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
    }

    [Test]
    public async Task test_GetCurrentUser_UserMissing()
    {
        var token = SessionToken.Create();
        var sessions = new FakeUserSessionRepository();
        sessions.Sessions.Add(new UserSession(Guid.NewGuid(), SessionToken.Hash(token), DateTime.UtcNow.AddDays(7)));
        var controller = AuthTestFactory.CreateController(new FakeUserRepository(), sessions, token);

        var result = await controller.GetCurrentUser();

        Assert.That(((ObjectResult)result.Result!).StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
    }
}

public class AuthLogoutTests
{
    [Test]
    public async Task test_Logout_TerminatesCurrentSession()
    {
        var userId = Guid.NewGuid();
        var first = new UserSession(userId, SessionToken.Hash("first-token"), DateTime.UtcNow.AddDays(7));
        var second = new UserSession(userId, SessionToken.Hash("second-token"), DateTime.UtcNow.AddDays(7));
        var sessions = new FakeUserSessionRepository();
        sessions.Sessions.Add(first);
        sessions.Sessions.Add(second);
        var controller = AuthTestFactory.CreateController(new FakeUserRepository(), sessions, "first-token");

        var result = await controller.Logout();

        Assert.That(result, Is.TypeOf<NoContentResult>());
        Assert.That(first.IsActive(DateTime.UtcNow), Is.False);
        Assert.That(second.IsActive(DateTime.UtcNow), Is.True);
        Assert.That(sessions.SaveCount, Is.EqualTo(1));
        var cookie = SetCookieHeaderValue.Parse(controller.Response.Headers.SetCookie.Single()!);
        Assert.That(cookie.Name.ToString(), Is.EqualTo(SessionAuthenticationHandler.CookieName));
        Assert.That(cookie.Value.ToString(), Is.Empty);
        Assert.That(cookie.Expires, Is.LessThan(DateTimeOffset.UtcNow));
    }

    [Test]
    public async Task test_Logout_CurrentUserUnauthorized()
    {
        var users = new FakeUserRepository();
        var user = AuthTestFactory.AddUser(users, "username", "sample password");
        var token = SessionToken.Create();
        var sessions = new FakeUserSessionRepository();
        sessions.Sessions.Add(new UserSession(user.Id, SessionToken.Hash(token), DateTime.UtcNow.AddDays(7)));
        var controller = AuthTestFactory.CreateController(users, sessions, token);

        await controller.Logout();

        var currentUser = await controller.GetCurrentUser();
        Assert.That(((ObjectResult)currentUser.Result!).StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
    }

    [Test]
    public async Task test_Logout_RepeatIsIdempotent()
    {
        var users = new FakeUserRepository();
        var user = AuthTestFactory.AddUser(users, "username", "sample password");
        var session = new UserSession(user.Id, SessionToken.Hash("test-token"), DateTime.UtcNow.AddDays(7));
        var sessions = new FakeUserSessionRepository();
        sessions.Sessions.Add(session);
        var controller = AuthTestFactory.CreateController(users, sessions, "test-token");

        await controller.Logout();
        var terminatedAt = session.TerminatedAt;
        var repeated = await controller.Logout();

        Assert.That(repeated, Is.TypeOf<NoContentResult>());
        Assert.That(session.TerminatedAt, Is.EqualTo(terminatedAt));
        Assert.That(sessions.SaveCount, Is.EqualTo(1));
    }

    [TestCase(null)]
    [TestCase("unknown-token")]
    public async Task test_Logout_NoSession(string? token)
    {
        var sessions = new FakeUserSessionRepository();
        var controller = AuthTestFactory.CreateController(new FakeUserRepository(), sessions, token);

        var result = await controller.Logout();

        Assert.That(result, Is.TypeOf<NoContentResult>());
        Assert.That(sessions.SaveCount, Is.Zero);
        Assert.That(controller.Response.Headers.SetCookie, Is.Not.Empty);
    }

    [Test]
    public void test_Logout_SaveFailure()
    {
        var session = new UserSession(Guid.NewGuid(), SessionToken.Hash("test-token"), DateTime.UtcNow.AddDays(7));
        var sessions = new FakeUserSessionRepository { FailOnSave = true };
        sessions.Sessions.Add(session);
        var controller = AuthTestFactory.CreateController(new FakeUserRepository(), sessions, "test-token");

        Assert.ThrowsAsync<InvalidOperationException>(() => controller.Logout());

        Assert.That(controller.Response.Headers.SetCookie, Is.Empty);
    }
}
