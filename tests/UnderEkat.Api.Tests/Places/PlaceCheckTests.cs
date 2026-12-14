using NUnit.Framework;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests.Places;

public class PlaceCheckTests
{
    [Test]
    public void test_Constructor_EmptyPlaceId()
    {
        Assert.Throws<ArgumentException>(() =>
            new PlaceCheck(Guid.Empty, Guid.NewGuid(), true, new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Test]
    public void test_Constructor_EmptyUserId()
    {
        Assert.Throws<ArgumentException>(() =>
            new PlaceCheck(Guid.NewGuid(), Guid.Empty, true, new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Test]
    public void test_CanBeRepeated_BeforeMonth()
    {
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true,
            new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(check.CanBeRepeated(new DateTime(2027, 1, 15, 0, 0, 0, DateTimeKind.Utc)), Is.False);
    }

    [Test]
    public void test_CanBeRepeated_ExactlyMonth()
    {
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true,
            new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(check.CanBeRepeated(new DateTime(2027, 1, 16, 0, 0, 0, DateTimeKind.Utc)), Is.True);
    }

    [Test]
    public void test_CanBeRepeated_EndOfMonth()
    {
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true,
            new DateTime(2026, 10, 31, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(check.CanBeRepeated(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc)), Is.True);
        Assert.That(check.CanBeRepeated(new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc)), Is.False);
    }

    [Test]
    public void test_Change_BeforeMonth()
    {
        var checkedAt = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc);
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true, checkedAt);

        Assert.Throws<InvalidOperationException>(() =>
            check.Change(false, new DateTime(2027, 1, 15, 0, 0, 0, DateTimeKind.Utc)));
        Assert.That(check.Ok, Is.True);
        Assert.That(check.CheckedAt, Is.EqualTo(checkedAt));
    }

    [Test]
    public void test_Change_AfterMonth()
    {
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true,
            new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc));
        var now = new DateTime(2027, 1, 16, 0, 0, 0, DateTimeKind.Utc);

        check.Change(false, now);

        Assert.That(check.Ok, Is.False);
        Assert.That(check.CheckedAt, Is.EqualTo(now));
    }
}
