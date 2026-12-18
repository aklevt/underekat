using NUnit.Framework;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests.Auth;

public class UserTests
{
    [Test]
    public void Create_LoginCase()
    {
        var user = new User("Username", "test-hash");
        var other = new User("username", "test-hash");

        Assert.That(user.Login, Is.EqualTo("Username"));
        Assert.That(user.NormalizedLogin, Is.EqualTo("username"));
        Assert.That(user.NormalizedLogin, Is.EqualTo(other.NormalizedLogin));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Create_EmptyLogin(string? login)
    {
        Assert.Throws<ArgumentException>(() => new User(login!, "test-hash"));
    }

    [TestCase("user name")]
    [TestCase("user@example.com")]
    [TestCase("Пользователь")]
    public void Create_InvalidLogin(string login)
    {
        Assert.Throws<ArgumentException>(() => new User(login, "test-hash"));
    }

    [TestCase("user@example.com", "символ @")]
    [TestCase("user name", "пробел")]
    public void Create_InvalidLoginMessage(string login, string expected)
    {
        var exception = Assert.Throws<ArgumentException>(() => new User(login, "test-hash"));

        Assert.That(exception!.Message, Does.Contain(expected));
    }

    [Test]
    public void Create_AllowedCharacters()
    {
        var user = new User("Username_123-test", "test-hash");

        Assert.That(user.Login, Is.EqualTo("Username_123-test"));
        Assert.That(user.PasswordHash, Is.EqualTo("test-hash"));
        Assert.That(user.Id, Is.Not.EqualTo(Guid.Empty));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Create_NoPasswordHash(string? passwordHash)
    {
        Assert.Throws<ArgumentException>(() => new User("username", passwordHash!));
    }
}
