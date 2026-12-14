using System.Text.Json;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Tests.TestSupport;

namespace UnderEkat.Api.Tests.Analytics;

public class ProductEventServiceTests
{
    private static readonly VisitInfo Visit = new(Guid.NewGuid(), Guid.NewGuid());
    private static readonly DateTime Now = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task test_Record_MapOpened()
    {
        var events = new FakeProductEventRecorder();
        var service = new ProductEventService(events);
        var request = CreateRequest("map_opened");

        var recorded = await service.RecordAsync(request, Visit, null, Now, CancellationToken.None);

        Assert.That(recorded, Is.True);
        var productEvent = events.QueuedEvents.Single();
        Assert.That(productEvent.Id, Is.EqualTo(request.Id));
        Assert.That(productEvent.VisitorId, Is.EqualTo(Visit.VisitorId));
        Assert.That(productEvent.VisitId, Is.EqualTo(Visit.VisitId));
        Assert.That(productEvent.Name, Is.EqualTo("map_opened"));
        Assert.That(productEvent.Payload, Is.EqualTo("{}"));
        Assert.That(productEvent.OccurredAt, Is.EqualTo(Now));
    }

    [Test]
    public async Task test_Record_WithoutVisit()
    {
        var events = new FakeProductEventRecorder();
        var service = new ProductEventService(events);

        var recorded = await service.RecordAsync(CreateRequest("map_opened"), null, null, Now,
            CancellationToken.None);

        Assert.That(recorded, Is.False);
        Assert.That(events.QueuedEvents, Is.Empty);
    }

    [Test]
    public async Task test_Record_EmptyId()
    {
        var events = new FakeProductEventRecorder();
        var service = new ProductEventService(events);
        var request = new CreateProductEventRequest(Guid.Empty, "map_opened", null, null);

        var recorded = await service.RecordAsync(request, Visit, null, Now, CancellationToken.None);

        Assert.That(recorded, Is.False);
        Assert.That(events.QueuedEvents, Is.Empty);
    }

    [Test]
    public async Task test_Record_SignedInWithoutUser()
    {
        var events = new FakeProductEventRecorder();
        var service = new ProductEventService(events);

        var recorded = await service.RecordAsync(CreateRequest("account_signed_in"), Visit, null, Now,
            CancellationToken.None);

        Assert.That(recorded, Is.False);
        Assert.That(events.QueuedEvents, Is.Empty);
    }

    [Test]
    public async Task test_Record_PlaceOpenedWithoutSource()
    {
        var events = new FakeProductEventRecorder();
        var service = new ProductEventService(events);
        var request = CreateRequest("place_opened", Payload($$"""{"placeId":"{{Guid.NewGuid()}}"}"""));

        var recorded = await service.RecordAsync(request, Visit, null, Now, CancellationToken.None);

        Assert.That(recorded, Is.False);
        Assert.That(events.QueuedEvents, Is.Empty);
    }

    /// <summary>
    /// При первом достижении остановки сохраняется только id маршрута
    /// </summary>
    [Test]
    public async Task test_Record_FirstStopReached()
    {
        var events = new FakeProductEventRecorder();
        var service = new ProductEventService(events);
        var routeId = Guid.NewGuid();
        var request = CreateRequest("first_stop_reached",
            Payload($$"""{"routeId":"{{routeId}}","device":"mobile"}"""));

        var recorded = await service.RecordAsync(request, Visit, null, Now, CancellationToken.None);

        Assert.That(recorded, Is.True);
        Assert.That(events.QueuedEvents.Single().Payload, Is.EqualTo($$"""{"routeId":"{{routeId}}"}"""));
    }

    private static CreateProductEventRequest CreateRequest(
        string name, JsonElement? payload = null, DateTimeOffset? occurredAt = null)
    {
        return new CreateProductEventRequest(Guid.NewGuid(), name, payload, occurredAt);
    }

    private static JsonElement Payload(string json)
    {
        return JsonSerializer.Deserialize<JsonElement>(json);
    }
}
