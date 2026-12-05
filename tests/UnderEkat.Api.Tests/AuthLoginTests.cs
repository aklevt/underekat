using Microsoft.AspNetCore.Identity;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests;

public class AuthLoginTests
{
    [Test]
    public async Task test_Login_CreatesSession()
    {
        var hasher = new PasswordHasher<string>();
        var user = new User("Username", hasher.HashPassword("Username", "sample password"));
        var users = new TestUserRepository { User = user };
        var sessions = new TestSessionRepository();
        var service = new AuthService(users, sessions, hasher);
        var before = DateTime.UtcNow;

        var result = await service.LoginAsync("USERNAME", "sample password");

        var session = sessions.SavedSessions.Single();
        Assert.That(users.RequestedLogin, Is.EqualTo("username"));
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
        var hasher = new PasswordHasher<string>();
        var user = new User("username", hasher.HashPassword("username", "sample password"));
        var sessions = new TestSessionRepository();
        var service = new AuthService(new TestUserRepository { User = user }, sessions, hasher);

        var exception = Assert.ThrowsAsync<InvalidCredentialsException>(() =>
            service.LoginAsync(login!, password!));

        Assert.That(exception!.Message, Is.EqualTo("Неверный логин или пароль"));
        Assert.That(sessions.SavedSessions, Is.Empty);
    }

    [Test]
    public async Task test_Login_SeparateSessions()
    {
        var hasher = new PasswordHasher<string>();
        var user = new User("username", hasher.HashPassword("username", "sample password"));
        var sessions = new TestSessionRepository();
        var service = new AuthService(new TestUserRepository { User = user }, sessions, hasher);

        var first = await service.LoginAsync("username", "sample password");
        var second = await service.LoginAsync("username", "sample password");

        Assert.That(first.Token, Is.Not.EqualTo(second.Token));
        Assert.That(sessions.SavedSessions, Has.Count.EqualTo(2));
        Assert.That(sessions.SavedSessions[0].Id, Is.Not.EqualTo(sessions.SavedSessions[1].Id));
        Assert.That(sessions.SavedSessions[0].IsActive(DateTime.UtcNow), Is.True);
    }

    [Test]
    public void test_Login_SaveFailure()
    {
        var hasher = new PasswordHasher<string>();
        var user = new User("username", hasher.HashPassword("username", "sample password"));
        var sessions = new TestSessionRepository { FailOnSave = true };
        var service = new AuthService(new TestUserRepository { User = user }, sessions, hasher);

        Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.LoginAsync("username", "sample password"));
    }

    private class TestUserRepository : IUserRepository
    {
        public Task<User?> FindByIdAsync(Guid id) => throw new NotSupportedException();

        public User? User { get; init; }
        public string? RequestedLogin { get; private set; }

        public Task<User?> FindByLoginAsync(string normalizedLogin)
        {
            RequestedLogin = normalizedLogin;
            return Task.FromResult(User?.NormalizedLogin == normalizedLogin ? User : null);
        }

        public Task<bool> ExistsAsync(string normalizedLogin) =>
            Task.FromResult(User?.NormalizedLogin == normalizedLogin);

        public Task AddAsync(User user) => throw new NotSupportedException();
    }

    private class TestSessionRepository : IUserSessionRepository
    {
        public Task SaveChangesAsync() => throw new NotSupportedException();

        public Task<UserSession?> FindByTokenHashAsync(string tokenHash) => throw new NotSupportedException();

        public List<UserSession> SavedSessions { get; } = [];
        public bool FailOnSave { get; init; }

        public Task AddAsync(UserSession session)
        {
            if (FailOnSave)
                throw new InvalidOperationException("Не удалось сохранить сессию");

            SavedSessions.Add(session);
            return Task.CompletedTask;
        }
    }
}
