using NUnit.Framework;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.ValueObjects;

namespace UnderEkat.Api.Tests.Places;

public class PlaceTests
{
    [Test]
    public void ChangeTags_Author()
    {
        var owner = Guid.NewGuid();
        var place = new Place(owner, "House", "", new Coordinates(56, 60));

        place.ChangeTags(owner, [" #Old   town ", "old town", "Architecture"]);

        Assert.That(place.Tags, Is.EqualTo(new[] { "Old town", "Architecture" }));
        Assert.Throws<ArgumentException>(() => place.ChangeTags(owner, ["New", " "]));
        Assert.Throws<UnauthorizedAccessException>(() => place.ChangeTags(Guid.NewGuid(), []));
        place.Delete(owner);
        Assert.Throws<InvalidOperationException>(() => place.ChangeTags(owner, []));
        Assert.That(place.Tags, Is.EqualTo(new[] { "Old town", "Architecture" }));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Create_EmptyName(string? name)
    {
        Assert.Throws<ArgumentException>(() =>
            new Place(Guid.NewGuid(), name!, "", new Coordinates(56, 60)));
    }

    [Test]
    public void Create_NoAuthor()
    {
        Assert.Throws<ArgumentException>(() =>
            new Place(Guid.Empty, "House", "", new Coordinates(56, 60)));
    }

    [Test]
    public void Update_ByAuthor()
    {
        var authorId = Guid.NewGuid();
        var place = new Place(authorId, "Old name", "", new Coordinates(56, 60), address: "Old address");

        place.Update(authorId, "New name", "New description", new Coordinates(57, 61), "New address");

        Assert.That(place.Name, Is.EqualTo("New name"));
        Assert.That(place.Description, Is.EqualTo("New description"));
        Assert.That(place.Address, Is.EqualTo("New address"));
        Assert.That(place.Location, Is.EqualTo(new Coordinates(57, 61)));
    }

    [Test]
    public void Update_ByStranger()
    {
        var place = new Place(Guid.NewGuid(), "House", "", new Coordinates(56, 60));
        var strangerId = Guid.NewGuid();

        Assert.Throws<UnauthorizedAccessException>(() =>
            place.Update(strangerId, "New name", "", new Coordinates(57, 61), "New address"));

        Assert.That(place.Name, Is.EqualTo("House"));
    }

    [Test]
    public void Delete_ByStranger()
    {
        var place = new Place(Guid.NewGuid(), "House", "", new Coordinates(56, 60));
        var strangerId = Guid.NewGuid();

        Assert.Throws<UnauthorizedAccessException>(() => place.Delete(strangerId));

        Assert.That(place.IsDeleted, Is.False);
    }

    [Test]
    public void Update_DeletedPlace()
    {
        var authorId = Guid.NewGuid();
        var place = new Place(authorId, "House", "", new Coordinates(56, 60));

        place.Delete(authorId);

        Assert.That(place.IsDeleted, Is.True);
        Assert.Throws<InvalidOperationException>(() =>
            place.Update(authorId, "New name", "", new Coordinates(57, 61), "New address"));
    }

    [Test]
    public void IsAvailableTo_AuthorNotPublished()
    {
        var authorId = Guid.NewGuid();
        var place = new Place(authorId, "House", "", new Coordinates(56, 60));

        Assert.That(place.IsAvailableTo(authorId), Is.True);
        Assert.That(place.IsAvailableTo(Guid.NewGuid()), Is.False);
    }

    [Test]
    public void IsAvailableTo_StrangerPublished()
    {
        var authorId = Guid.NewGuid();
        var place = new Place(authorId, "House", "", new Coordinates(56, 60));
        place.Publish(authorId);

        Assert.That(place.IsAvailableTo(Guid.NewGuid()), Is.True);
    }

    [Test]
    public void IsAvailableTo_Deleted()
    {
        var authorId = Guid.NewGuid();
        var place = new Place(authorId, "House", "", new Coordinates(56, 60));
        place.Publish(authorId);
        place.Delete(authorId);

        Assert.That(place.IsAvailableTo(authorId), Is.False);
        Assert.That(place.IsAvailableTo(Guid.NewGuid()), Is.False);
    }
}
