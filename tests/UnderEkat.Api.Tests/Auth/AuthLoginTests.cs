using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests.Auth;

public class AuthLoginTests
{
    [Test]
    public async Task test_Login_CreatesSession()
    {
        var hasher = new PasswordHasher<string>();
        var users = new FakeUserRepository();
        var user = AuthTestFactory.AddUser(users, "username", "sample password");
        var sessions = new FakeUserSessionRepository();
        var service = new AuthService(users, sessions, hasher);
        var before = DateTime.UtcNow;

        var result = await service.LoginAsync("USERNAME", "sample password");

        var session = sessions.Sessions.Single();
        Assert.That(users.LastRequestedLogin, Is.EqualTo("username"));
        Assert.That(session.UserId, Is.EqualTo(user.Id));
        Assert.That(session.TokenHash, Is.EqualTo(SessionToken.Hash(result.Token)));
        Assert.That(session.TokenHash, Is.Not.EqualTo(result.Token));
        Assert.That(session.ExpiresAt, Is.EqualTo(result.ExpiresAt));
        Assert.That(result.ExpiresAt, Is.InRange(before.AddDays(7), DateTime.UtcNow.AddDays(7)));
        Assert.That(session.IsActive(DateTime.UtcNow), Is.True);
    }

    [TestCase("missing", "sample password")]
    [TestCase("username", "wrong password")]
    [TestCase("", "sample password")]
    [TestCase("username", "")]
    [TestCase(null, "sample password")]
    [TestCase("username", null)]
    public void test_Login_InvalidCredentials(string? login, string? password)
    {
        var users = new FakeUserRepository();
        AuthTestFactory.AddUser(users, "username", "sample password");
        var sessions = new FakeUserSessionRepository();
        var service = new AuthService(users, sessions, new PasswordHasher<string>());

        var exception = Assert.ThrowsAsync<InvalidCredentialsException>(() =>
            service.LoginAsync(login!, password!));

        Assert.That(exception!.Message, Is.EqualTo("Неверный логин или пароль"));
        Assert.That(sessions.Sessions, Is.Empty);
    }

    [Test]
    public async Task test_Login_SeparateSessions()
    {
        var users = new FakeUserRepository();
        AuthTestFactory.AddUser(users, "username", "sample password");
        var sessions = new FakeUserSessionRepository();
        var service = new AuthService(users, sessions, new PasswordHasher<string>());

        var first = await service.LoginAsync("username", "sample password");
        var second = await service.LoginAsync("username", "sample password");

        Assert.That(first.Token, Is.Not.EqualTo(second.Token));
        Assert.That(sessions.Sessions, Has.Count.EqualTo(2));
        Assert.That(sessions.Sessions[0].Id, Is.Not.EqualTo(sessions.Sessions[1].Id));
        Assert.That(sessions.Sessions[0].IsActive(DateTime.UtcNow), Is.True);
    }

    [Test]
    public void test_Login_SaveFailure()
    {
        var users = new FakeUserRepository();
        AuthTestFactory.AddUser(users, "username", "sample password");
        var sessions = new FakeUserSessionRepository { FailOnAdd = true };
        var service = new AuthService(users, sessions, new PasswordHasher<string>());

        Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.LoginAsync("username", "sample password"));
    }
}

public class AuthLoginControllerTests
{
    [Test]
    public async Task test_Login_SetsCookie()
    {
        var users = new FakeUserRepository();
        AuthTestFactory.AddUser(users, "username", "sample password");
        var sessions = new FakeUserSessionRepository();
        var controller = AuthTestFactory.CreateController(users, sessions);

        var result = await controller.Login(new LoginRequest
        {
            Login = "username", Password = "sample password"
        });

        Assert.That(result, Is.TypeOf<NoContentResult>());
        var header = controller.Response.Headers.SetCookie.Single()!;
        var cookie = SetCookieHeaderValue.Parse(header);
        Assert.That(cookie.Name.ToString(), Is.EqualTo(SessionAuthenticationHandler.CookieName));
        Assert.That(cookie.HttpOnly, Is.True);
        Assert.That(cookie.Expires!.Value.UtcDateTime,
            Is.EqualTo(sessions.Sessions.Single().ExpiresAt).Within(TimeSpan.FromSeconds(1)));
        Assert.That(SessionToken.Hash(cookie.Value.ToString()), Is.EqualTo(sessions.Sessions.Single().TokenHash));
    }

    [TestCase("missing", "sample password")]
    [TestCase("username", "wrong password")]
    public async Task test_Login_InvalidCredentials(string login, string password)
    {
        var users = new FakeUserRepository();
        AuthTestFactory.AddUser(users, "username", "sample password");
        var sessions = new FakeUserSessionRepository();
        var controller = AuthTestFactory.CreateController(users, sessions);

        var result = await controller.Login(new LoginRequest { Login = login, Password = password });

        var response = (ObjectResult)result;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
        Assert.That(((ProblemDetails)response.Value!).Title, Is.EqualTo("Неверный логин или пароль"));
        Assert.That(controller.Response.Headers.SetCookie, Is.Empty);
        Assert.That(sessions.Sessions, Is.Empty);
    }

    [Test]
    public void test_Login_SaveFailure_NoCookie()
    {
        var users = new FakeUserRepository();
        AuthTestFactory.AddUser(users, "username", "sample password");
        var sessions = new FakeUserSessionRepository { FailOnAdd = true };
        var controller = AuthTestFactory.CreateController(users, sessions);

        Assert.ThrowsAsync<InvalidOperationException>(() => controller.Login(new LoginRequest
        {
            Login = "username", Password = "sample password"
        }));

        Assert.That(controller.Response.Headers.SetCookie, Is.Empty);
    }
}
