using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Controllers;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Tests.TestSupport;

namespace UnderEkat.Api.Tests.Auth;

public class FakeUserRepository : IUserRepository
{
    public List<User> Users { get; } = [];
    public string? LastRequestedLogin { get; private set; }
    public int ExistsCount { get; private set; }
    public bool LoginTakenOnAdd { get; init; }

    public Task<bool> ExistsAsync(string normalizedLogin)
    {
        ExistsCount++;
        return Task.FromResult(Users.Any(user => user.NormalizedLogin == normalizedLogin));
    }

    public Task<User?> FindByLoginAsync(string normalizedLogin)
    {
        LastRequestedLogin = normalizedLogin;
        return Task.FromResult(Users.SingleOrDefault(user => user.NormalizedLogin == normalizedLogin));
    }

    public Task<User?> FindByIdAsync(Guid id) =>
        Task.FromResult(Users.SingleOrDefault(user => user.Id == id));

    public Task AddAsync(User user)
    {
        if (LoginTakenOnAdd)
            throw new LoginAlreadyTakenException();

        Users.Add(user);
        return Task.CompletedTask;
    }
}

public class FakeUserSessionRepository : IUserSessionRepository
{
    public List<UserSession> Sessions { get; } = [];
    public int SaveCount { get; private set; }
    public bool FailOnAdd { get; init; }
    public bool FailOnSave { get; init; }

    public Task AddAsync(UserSession session)
    {
        if (FailOnAdd)
            throw new InvalidOperationException("Не удалось сохранить сессию");

        Sessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<UserSession?> FindByTokenHashAsync(string tokenHash) =>
        Task.FromResult(Sessions.SingleOrDefault(session => session.TokenHash == tokenHash));

    public Task SaveChangesAsync()
    {
        if (FailOnSave)
            throw new InvalidOperationException("Не удалось сохранить сессию");

        SaveCount++;
        return Task.CompletedTask;
    }
}

public static class AuthTestFactory
{
    public static AuthController CreateController(
        FakeUserRepository users, FakeUserSessionRepository sessions, string? token = null)
    {
        var auth = new AuthService(users, sessions, new PasswordHasher<string>());
        var context = new DefaultHttpContext();
        if (token != null)
            context.Request.Headers.Cookie = $"{SessionAuthenticationHandler.CookieName}={token}";

        return new AuthController(auth, new TestHostEnvironment())
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
    }

    public static User AddUser(FakeUserRepository users, string login, string password)
    {
        var user = new User(login, new PasswordHasher<string>().HashPassword(login, password));
        users.Users.Add(user);
        return user;
    }
}
