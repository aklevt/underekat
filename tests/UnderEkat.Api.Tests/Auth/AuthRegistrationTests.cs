using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests.Auth;

public class AuthRegistrationTests
{
    [Test]
    public async Task test_Register_SavesUser()
    {
        var users = new FakeUserRepository();
        var hasher = new PasswordHasher<string>();
        var service = new AuthService(users, new FakeUserSessionRepository(), hasher);
        var password = "sample password";

        var user = await service.RegisterAsync("Username", password);

        Assert.That(users.Users.Single(), Is.SameAs(user));
        Assert.That(user.Login, Is.EqualTo("Username"));
        Assert.That(user.NormalizedLogin, Is.EqualTo("username"));
        Assert.That(user.PasswordHash, Is.Not.EqualTo(password));
        Assert.That(hasher.VerifyHashedPassword(user.Login, user.PasswordHash, password),
            Is.EqualTo(PasswordVerificationResult.Success));
        Assert.That(hasher.VerifyHashedPassword(user.Login, user.PasswordHash, "wrong password"),
            Is.EqualTo(PasswordVerificationResult.Failed));
    }

    [Test]
    public async Task test_Register_SamePasswordDifferentHash()
    {
        var service = new AuthService(new FakeUserRepository(), new FakeUserSessionRepository(),
            new PasswordHasher<string>());

        var first = await service.RegisterAsync("username1", "sample password");
        var second = await service.RegisterAsync("username2", "sample password");

        Assert.That(first.PasswordHash, Is.Not.EqualTo(second.PasswordHash));
    }

    [Test]
    public void test_Register_LoginTaken()
    {
        var users = new FakeUserRepository();
        users.Users.Add(new User("username", "existing-password-hash"));
        var service = new AuthService(users, new FakeUserSessionRepository(), new PasswordHasher<string>());

        Assert.ThrowsAsync<LoginAlreadyTakenException>(() =>
            service.RegisterAsync("Username", "sample password"));

        Assert.That(users.Users, Has.Count.EqualTo(1));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("user name")]
    public void test_Register_InvalidLogin(string? login)
    {
        var users = new FakeUserRepository();
        var service = new AuthService(users, new FakeUserSessionRepository(), new PasswordHasher<string>());

        Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync(login!, "sample password"));

        Assert.That(users.ExistsCount, Is.Zero);
        Assert.That(users.Users, Is.Empty);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("            ")]
    [TestCase("short")]
    public void test_Register_InvalidPassword(string? password)
    {
        var users = new FakeUserRepository();
        var service = new AuthService(users, new FakeUserSessionRepository(), new PasswordHasher<string>());

        Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync("username", password!));

        Assert.That(users.ExistsCount, Is.Zero);
        Assert.That(users.Users, Is.Empty);
    }

    [Test]
    public void test_Register_PasswordTooLong()
    {
        var users = new FakeUserRepository();
        var service = new AuthService(users, new FakeUserSessionRepository(), new PasswordHasher<string>());

        Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync("username", new string('a', 129)));

        Assert.That(users.Users, Is.Empty);
    }

    [TestCase(8)]
    [TestCase(128)]
    public async Task test_Register_PasswordLength(int length)
    {
        var users = new FakeUserRepository();
        var service = new AuthService(users, new FakeUserSessionRepository(), new PasswordHasher<string>());

        await service.RegisterAsync("username", new string('a', length));

        Assert.That(users.Users, Is.Not.Empty);
    }
}

public class AuthRegisterControllerTests
{
    [Test]
    public async Task test_Register_Created()
    {
        var users = new FakeUserRepository();
        var controller = AuthTestFactory.CreateController(users, new FakeUserSessionRepository());

        var result = await controller.Register(new RegisterRequest
        {
            Login = "Username", Password = "sample password"
        });

        var response = (ObjectResult)result.Result!;
        var user = (UserResponse)response.Value!;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status201Created));
        Assert.That(user.Id, Is.EqualTo(users.Users.Single().Id));
        Assert.That(user.Login, Is.EqualTo("Username"));

        var json = JsonSerializer.SerializeToElement(user, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.That(json.EnumerateObject().Select(property => property.Name),
            Is.EquivalentTo(new[] { "id", "login" }));
    }

    [TestCase("user name", "sample password")]
    [TestCase("username", "short")]
    [TestCase("", "")]
    public async Task test_Register_InvalidData(string login, string password)
    {
        var users = new FakeUserRepository();
        var controller = AuthTestFactory.CreateController(users, new FakeUserSessionRepository());

        var result = await controller.Register(new RegisterRequest { Login = login, Password = password });

        var response = (ObjectResult)result.Result!;
        var problem = (ProblemDetails)response.Value!;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
        Assert.That(problem.Detail, Is.Not.Empty);
        Assert.That(users.Users, Is.Empty);
    }

    [Test]
    public async Task test_Register_LoginTakenOnAdd()
    {
        var users = new FakeUserRepository { LoginTakenOnAdd = true };
        var controller = AuthTestFactory.CreateController(users, new FakeUserSessionRepository());

        var result = await controller.Register(new RegisterRequest
        {
            Login = "username", Password = "sample password"
        });

        var response = (ObjectResult)result.Result!;
        var problem = (ProblemDetails)response.Value!;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status409Conflict));
        Assert.That(problem.Title, Is.EqualTo("Логин уже занят"));
    }
}
