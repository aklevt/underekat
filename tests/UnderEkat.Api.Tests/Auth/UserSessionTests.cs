using NUnit.Framework;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests.Auth;

public class UserSessionTests
{
    [Test]
    public void IsActive_NewSession()
    {
        var session = new UserSession(Guid.NewGuid(), "test-token-hash", DateTime.UtcNow.AddDays(7));

        Assert.That(session.IsActive(session.CreatedAt), Is.True);
    }

    [Test]
    public void IsActive_Expired()
    {
        var session = new UserSession(Guid.NewGuid(), "test-token-hash", DateTime.UtcNow.AddDays(7));

        Assert.That(session.IsActive(session.ExpiresAt.AddSeconds(-1)), Is.True);
        Assert.That(session.IsActive(session.ExpiresAt), Is.False);
        Assert.That(session.IsActive(session.ExpiresAt.AddSeconds(1)), Is.False);
    }

    [Test]
    public void Terminate_OneSession()
    {
        var userId = Guid.NewGuid();
        var expiresAt = DateTime.UtcNow.AddDays(7);
        var first = new UserSession(userId, "first-token-hash", expiresAt);
        var second = new UserSession(userId, "second-token-hash", expiresAt);

        first.Terminate();

        Assert.That(first.TerminatedAt, Is.Not.Null);
        Assert.That(first.IsActive(DateTime.UtcNow), Is.False);
        Assert.That(second.IsActive(DateTime.UtcNow), Is.True);
    }

    [Test]
    public void Terminate_Twice()
    {
        var session = new UserSession(Guid.NewGuid(), "test-token-hash", DateTime.UtcNow.AddDays(7));
        session.Terminate();
        var terminatedAt = session.TerminatedAt;

        session.Terminate();

        Assert.That(session.TerminatedAt, Is.EqualTo(terminatedAt));
    }

    [Test]
    public void Create_NoUser()
    {
        Assert.Throws<ArgumentException>(() =>
            new UserSession(Guid.Empty, "test-token-hash", DateTime.UtcNow.AddDays(7)));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Create_NoTokenHash(string? tokenHash)
    {
        Assert.Throws<ArgumentException>(() =>
            new UserSession(Guid.NewGuid(), tokenHash!, DateTime.UtcNow.AddDays(7)));
    }

    [Test]
    public void Create_PastExpiration()
    {
        Assert.Throws<ArgumentException>(() =>
            new UserSession(Guid.NewGuid(), "test-token-hash", DateTime.UtcNow.AddDays(-1)));
    }
}