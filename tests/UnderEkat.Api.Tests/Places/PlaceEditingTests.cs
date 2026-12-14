using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.ValueObjects;

namespace UnderEkat.Api.Tests.Places;

public class PlaceEditingTests
{
    private Guid authorId;
    private Place userPlace = null!;
    private Place officialPlace = null!;

    [SetUp]
    public void SetUp()
    {
        authorId = Guid.NewGuid();
        userPlace = new Place(authorId, "House", "", new Coordinates(56, 60));
        officialPlace = new Place(SystemUsers.UnderEkatId, "House", "", new Coordinates(56, 60));
    }

    [Test]
    public void test_CanEdit_Author() =>
        Assert.That(PlaceEditing.CanEdit(userPlace, authorId, false), Is.True);

    [Test]
    public void test_CanEdit_Stranger() =>
        Assert.That(PlaceEditing.CanEdit(userPlace, Guid.NewGuid(), false), Is.False);

    [Test]
    public void test_CanEdit_Guest() =>
        Assert.That(PlaceEditing.CanEdit(userPlace, null, false), Is.False);

    [Test]
    public void test_CanEdit_EditorOfficialPlace() =>
        Assert.That(PlaceEditing.CanEdit(officialPlace, Guid.NewGuid(), true), Is.True);

    [Test]
    public void test_CanEdit_EditorOtherUserPlace() =>
        Assert.That(PlaceEditing.CanEdit(userPlace, Guid.NewGuid(), true), Is.False);

    [Test]
    public void test_CanEdit_DeletedPlace()
    {
        userPlace.Delete(authorId);

        Assert.That(PlaceEditing.CanEdit(userPlace, authorId, false), Is.False);
    }
}