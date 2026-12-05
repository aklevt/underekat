using Microsoft.AspNetCore.Identity;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests;

public class AuthRegistrationTests
{
    [Test]
    public async Task test_Register_SavesUser()
    {
        var users = new TestUserRepository();
        var hasher = new PasswordHasher<string>();
        var service = new AuthService(users, new UnusedSessionRepository(), hasher);
        var password = "sample password";

        var user = await service.RegisterAsync("Username", password);

        Assert.That(users.SavedUser, Is.SameAs(user));
        Assert.That(user.Login, Is.EqualTo("Username"));
        Assert.That(user.NormalizedLogin, Is.EqualTo("username"));
        Assert.That(user.PasswordHash, Is.Not.EqualTo(password));
        Assert.That(hasher.VerifyHashedPassword(user.Login, user.PasswordHash, password),
            Is.EqualTo(PasswordVerificationResult.Success));
        Assert.That(hasher.VerifyHashedPassword(user.Login, user.PasswordHash, "wrong password"),
            Is.EqualTo(PasswordVerificationResult.Failed));
    }

    [Test]
    public async Task test_Register_SamePassword()
    {
        var service = new AuthService(new TestUserRepository(), new UnusedSessionRepository(), new PasswordHasher<string>());

        var first = await service.RegisterAsync("username1", "sample password");
        var second = await service.RegisterAsync("username2", "sample password");

        Assert.That(first.PasswordHash, Is.Not.EqualTo(second.PasswordHash));
    }

    [Test]
    public void test_Register_LoginTaken()
    {
        var users = new TestUserRepository { ExistingLogin = "username" };
        var service = new AuthService(users, new UnusedSessionRepository(), new PasswordHasher<string>());

        Assert.ThrowsAsync<LoginAlreadyTakenException>(() =>
            service.RegisterAsync("Username", "sample password"));

        Assert.That(users.SavedUser, Is.Null);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("user name")]
    public void test_Register_InvalidLogin(string? login)
    {
        var users = new TestUserRepository();
        var service = new AuthService(users, new UnusedSessionRepository(), new PasswordHasher<string>());

        Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync(login!, "sample password"));

        Assert.That(users.CheckedLogin, Is.False);
        Assert.That(users.SavedUser, Is.Null);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("            ")]
    [TestCase("short")]
    public void test_Register_InvalidPassword(string? password)
    {
        var users = new TestUserRepository();
        var service = new AuthService(users, new UnusedSessionRepository(), new PasswordHasher<string>());

        Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync("username", password!));

        Assert.That(users.CheckedLogin, Is.False);
        Assert.That(users.SavedUser, Is.Null);
    }

    [Test]
    public void test_Register_PasswordTooLong()
    {
        var users = new TestUserRepository();
        var service = new AuthService(users, new UnusedSessionRepository(), new PasswordHasher<string>());

        Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync("username", new string('a', 129)));

        Assert.That(users.SavedUser, Is.Null);
    }

    [TestCase(12)]
    [TestCase(128)]
    public async Task test_Register_PasswordLength(int length)
    {
        var users = new TestUserRepository();
        var service = new AuthService(users, new UnusedSessionRepository(), new PasswordHasher<string>());

        await service.RegisterAsync("username", new string('a', length));

        Assert.That(users.SavedUser, Is.Not.Null);
    }

    private class TestUserRepository : IUserRepository
    {
        public Task<User?> FindByIdAsync(Guid id) => throw new NotSupportedException();

        public Task<User?> FindByLoginAsync(string normalizedLogin) => Task.FromResult<User?>(null);

        public string? ExistingLogin { get; init; }
        public bool CheckedLogin { get; private set; }
        public User? SavedUser { get; private set; }

        public Task<bool> ExistsAsync(string normalizedLogin)
        {
            CheckedLogin = true;
            return Task.FromResult(normalizedLogin == ExistingLogin);
        }

        public Task AddAsync(User user)
        {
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
