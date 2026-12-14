using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Tests.TestSupport;

namespace UnderEkat.Api.Tests.Collections;

public class SavedCollectionServiceTests
{
    private static readonly VisitInfo Visit = new(Guid.NewGuid(), Guid.NewGuid());

    [Test]
    public async Task test_Save_Unavailable()
    {
        var collections = new FakeCollectionRepository { IsAvailable = false, SavedNonempty = false };
        var unitOfWork = new FakeUnitOfWork();
        var events = new FakeProductEventRecorder();
        var service = new SavedCollectionService(collections, unitOfWork, events);

        var saved = await service.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), Visit, CancellationToken.None);

        Assert.That(saved, Is.False);
        Assert.That(events.DirectEvents, Is.Empty);
        Assert.That(unitOfWork.SaveCount, Is.EqualTo(0));
        Assert.That(unitOfWork.CommitCount, Is.EqualTo(0));
    }

    [Test]
    public async Task test_Save_FirstNonempty()
    {
        var collections = new FakeCollectionRepository { IsAvailable = true, SavedNonempty = true };
        var unitOfWork = new FakeUnitOfWork();
        var events = new FakeProductEventRecorder();
        var service = new SavedCollectionService(collections, unitOfWork, events);

        var saved = await service.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), Visit, CancellationToken.None);

        Assert.That(saved, Is.True);
        Assert.That(events.DirectEvents.Select(recorded => recorded.Name), Is.EqualTo(new[] { "collection_saved" }));
        Assert.That(unitOfWork.SaveCount, Is.EqualTo(1));
        Assert.That(unitOfWork.CommitCount, Is.EqualTo(1));
    }

    /// <summary>
    /// Повторное сохранение и сохранение пустой подборки завершаются без события
    /// </summary>
    [Test]
    public async Task test_Save_NothingToRecord()
    {
        var collections = new FakeCollectionRepository { IsAvailable = true, SavedNonempty = false };
        var unitOfWork = new FakeUnitOfWork();
        var events = new FakeProductEventRecorder();
        var service = new SavedCollectionService(collections, unitOfWork, events);

        var saved = await service.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), Visit, CancellationToken.None);

        Assert.That(saved, Is.True);
        Assert.That(events.DirectEvents, Is.Empty);
        Assert.That(unitOfWork.SaveCount, Is.EqualTo(0));
        Assert.That(unitOfWork.CommitCount, Is.EqualTo(1));
    }
}
