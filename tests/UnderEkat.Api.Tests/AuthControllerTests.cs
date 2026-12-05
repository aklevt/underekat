using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Controllers;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests;

public class AuthControllerTests
{
    [Test]
    public async Task test_Register_Created()
    {
        var users = new TestUserRepository();
        var controller = CreateController(users);

        var result = await controller.Register(new RegisterRequest
        {
            Login = "Username", Password = "sample password"
        });

        var response = (ObjectResult)result.Result!;
        var user = (UserResponse)response.Value!;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status201Created));
        Assert.That(user.Id, Is.EqualTo(users.SavedUser!.Id));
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
        var users = new TestUserRepository();
        var controller = CreateController(users);

        var result = await controller.Register(new RegisterRequest { Login = login, Password = password });

        var response = (ObjectResult)result.Result!;
        var problem = (ProblemDetails)response.Value!;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
        Assert.That(problem.Detail, Is.Not.Empty);
        Assert.That(users.SavedUser, Is.Null);
    }

    [Test]
    public async Task test_Register_LoginTakenOnSave()
    {
        var users = new TestUserRepository { LoginTakenOnSave = true };
        var controller = CreateController(users);

        var result = await controller.Register(new RegisterRequest
        {
            Login = "username", Password = "sample password"
        });

        var response = (ObjectResult)result.Result!;
        var problem = (ProblemDetails)response.Value!;
        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status409Conflict));
        Assert.That(problem.Title, Is.EqualTo("Логин уже занят"));
    }

    private static AuthController CreateController(IUserRepository users)
    {
        var auth = new AuthService(users, new UnusedSessionRepository(), new PasswordHasher<string>());
        return new AuthController(auth, new TestHostEnvironment())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    private class TestUserRepository : IUserRepository
    {
        public Task<User?> FindByIdAsync(Guid id) => throw new NotSupportedException();

        public Task<User?> FindByLoginAsync(string normalizedLogin) => Task.FromResult<User?>(null);

        public bool LoginTakenOnSave { get; init; }
        public User? SavedUser { get; private set; }

        public Task<bool> ExistsAsync(string normalizedLogin) => Task.FromResult(false);

        public Task AddAsync(User user)
        {
            if (LoginTakenOnSave)
                throw new LoginAlreadyTakenException();

            SavedUser = user;
            return Task.CompletedTask;
        }
    }

    private class UnusedSessionRepository : IUserSessionRepository
    {
        public Task SaveChangesAsync() => throw new NotSupportedException();

        public Task<UserSession?> FindByTokenHashAsync(string tokenHash) => throw new NotSupportedException();

        public Task AddAsync(UserSession session) => throw new NotSupportedException();
    }
}
