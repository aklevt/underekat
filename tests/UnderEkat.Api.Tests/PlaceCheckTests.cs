using NUnit.Framework;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests;

public class PlaceCheckTests
{
    [Test]
    public void test_Constructor_EmptyPlaceId()
    {
        Assert.Throws<ArgumentException>(() =>
            new PlaceCheck(Guid.Empty, Guid.NewGuid(), true, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Test]
    public void test_Constructor_EmptyUserId()
    {
        Assert.Throws<ArgumentException>(() =>
            new PlaceCheck(Guid.NewGuid(), Guid.Empty, true, new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Test]
    public void test_CanBeRepeated_BeforeMonth()
    {
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true,
            new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(check.CanBeRepeated(new DateTime(2027, 2, 9, 0, 0, 0, DateTimeKind.Utc)), Is.False);
    }

    [Test]
    public void test_CanBeRepeated_ExactlyMonth()
    {
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true,
            new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(check.CanBeRepeated(new DateTime(2027, 2, 10, 0, 0, 0, DateTimeKind.Utc)), Is.True);
    }

    [Test]
    public void test_CanBeRepeated_EndOfMonth()
    {
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true,
            new DateTime(2027, 1, 31, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(check.CanBeRepeated(new DateTime(2027, 2, 28, 0, 0, 0, DateTimeKind.Utc)), Is.True);
        Assert.That(check.CanBeRepeated(new DateTime(2027, 2, 27, 0, 0, 0, DateTimeKind.Utc)), Is.False);
    }

    [Test]
    public void test_Change_BeforeMonth()
    {
        var checkedAt = new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc);
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true, checkedAt);

        Assert.Throws<InvalidOperationException>(() =>
            check.Change(false, new DateTime(2027, 2, 9, 0, 0, 0, DateTimeKind.Utc)));
        Assert.That(check.Ok, Is.True);
        Assert.That(check.CheckedAt, Is.EqualTo(checkedAt));
    }

    [Test]
    public void test_Change_AfterMonth()
    {
        var check = new PlaceCheck(Guid.NewGuid(), Guid.NewGuid(), true,
            new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc));
        var now = new DateTime(2027, 2, 10, 0, 0, 0, DateTimeKind.Utc);

        check.Change(false, now);

        Assert.That(check.Ok, Is.False);
        Assert.That(check.CheckedAt, Is.EqualTo(now));
    }
}
