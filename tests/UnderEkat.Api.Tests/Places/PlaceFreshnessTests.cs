using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests.Places;

public class PlaceFreshnessTests
{
    [Test]
    public void test_From_NoChecks()
    {
        var freshness = PlaceFreshness.From([]);

        Assert.That(freshness.LastCheckedAt, Is.Null);
        Assert.That(freshness.LastCheckOk, Is.Null);
        Assert.That(freshness.ConfirmationCount, Is.EqualTo(0));
    }

    [Test]
    public void test_From_LastCheckDecidesResult()
    {
        var placeId = Guid.NewGuid();
        var older = new PlaceCheck(placeId, Guid.NewGuid(), true, new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc));
        var newer = new PlaceCheck(placeId, Guid.NewGuid(), false, new DateTime(2026, 12, 26, 0, 0, 0, DateTimeKind.Utc));

        var freshness = PlaceFreshness.From([newer, older]);

        Assert.That(freshness.LastCheckedAt, Is.EqualTo(newer.CheckedAt));
        Assert.That(freshness.LastCheckOk, Is.False);
        Assert.That(freshness.ConfirmationCount, Is.EqualTo(1));
    }

    [Test]
    public void test_From_ConfirmationCount()
    {
        var placeId = Guid.NewGuid();
        var first = new PlaceCheck(placeId, Guid.NewGuid(), true, new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc));
        var second = new PlaceCheck(placeId, Guid.NewGuid(), true, new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc));
        var third = new PlaceCheck(placeId, Guid.NewGuid(), false, new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc));

        var freshness = PlaceFreshness.From([first, second, third]);

        Assert.That(freshness.LastCheckedAt, Is.EqualTo(third.CheckedAt));
        Assert.That(freshness.LastCheckOk, Is.False);
        Assert.That(freshness.ConfirmationCount, Is.EqualTo(2));
    }
}
