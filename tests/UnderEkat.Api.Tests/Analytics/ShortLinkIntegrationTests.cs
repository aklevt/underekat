using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using NUnit.Framework;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Infrastructure;
using UnderEkat.Api.Tests.TestSupport;

namespace UnderEkat.Api.Tests.Analytics;

[TestFixture]
public class ShortLinkIntegrationTests
{
    private TestPostgres postgres = null!;
    private ApiFactory factory = null!;
    private HttpClient client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        postgres = await TestPostgres.StartAsync();
        await ApplyMigrationsAsync();
        factory = new ApiFactory(postgres.ConnectionString);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        client?.Dispose();
        await factory.DisposeAsync();
        await postgres.DisposeAsync();
    }

    [SetUp]
    public void SetUp()
    {
        client = factory.CreateCookiedClient();
        DeleteEventsAsync().GetAwaiter().GetResult();
    }

    [TearDown]
    public void TearDown() => client.Dispose();

    [Test]
    public async Task DefaultSlug_RedirectsToRootAndRecordsEvent()
    {
        var response = await client.GetAsync("/s/test_source");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Found));
        Assert.That(response.Headers.Location?.ToString(), Is.EqualTo("/"));

        var events = await ReadEventsAsync();
        var productEvent = events.SingleOrDefault(e => e.Slug == "test_source");
        Assert.That(productEvent, Is.Not.Null);
        Assert.That(productEvent!.Source, Is.EqualTo("test_source"));
        Assert.That(productEvent!.TargetUrl, Is.EqualTo("/"));
    }

    [Test]
    public async Task OverriddenSlug_RedirectsToTargetUrl()
    {
        var response = await client.GetAsync("/s/dev-null");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Found));
        Assert.That(response.Headers.Location?.ToString(), Is.EqualTo("/dev/null"));

        var productEvent = (await ReadEventsAsync()).Single(e => e.Slug == "dev-null");
        Assert.That(productEvent.TargetUrl, Is.EqualTo("/dev/null"));
    }

    [Test]
    public async Task DefaultSlug_SetsVisitorCookieAndReusesIt()
    {
        var response = await client.GetAsync("/s/test_source");
        var cookies = SetCookieHeaderValue.ParseList(response.Headers.GetValues("Set-Cookie").ToList());
        var visitorCookie = cookies.Single(cookie => cookie.Name == ProductAnalytics.VisitorCookie);
        var visitCookie = cookies.Single(cookie => cookie.Name == ProductAnalytics.VisitCookie);
        var visitorId = Guid.Parse(visitorCookie.Value.ToString());
        var visitId = Guid.Parse(visitCookie.Value.ToString());

        var firstEvent = (await ReadEventsAsync()).Single();
        Assert.That(firstEvent.VisitorId, Is.EqualTo(visitorId));
        Assert.That(firstEvent.VisitId, Is.EqualTo(visitId));

        await client.GetAsync("/s/test_source");

        var events = await ReadEventsAsync();
        Assert.That(events, Has.Count.EqualTo(2));
        Assert.That(events.Select(item => item.VisitorId), Is.All.EqualTo(visitorId));
        Assert.That(events.Select(item => item.VisitId), Is.All.EqualTo(visitId));
    }

    private async Task ApplyMigrationsAsync()
    {
        var options = new DbContextOptionsBuilder<UnderEkatDbContext>()
            .UseNpgsql(postgres.ConnectionString)
            .Options;
        await using var db = new UnderEkatDbContext(options);
        await db.Database.MigrateAsync();
    }

    private async Task DeleteEventsAsync()
    {
        var options = new DbContextOptionsBuilder<UnderEkatDbContext>()
            .UseNpgsql(postgres.ConnectionString)
            .Options;
        await using var db = new UnderEkatDbContext(options);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM product_events");
    }

    /// <summary>
    /// Возвращает данные по открытым коротким ссылкам из событий аналитики
    /// </summary>
    private async Task<List<RecordedEvent>> ReadEventsAsync()
    {
        var options = new DbContextOptionsBuilder<UnderEkatDbContext>()
            .UseNpgsql(postgres.ConnectionString)
            .Options;
        await using var db = new UnderEkatDbContext(options);
        var rows = await db
            .ProductEvents.Where(e => e.Name == "short_link_opened")
            .OrderBy(e => e.RecordedAt)
            .Select(e => new { e.Payload, e.VisitorId, e.VisitId })
            .ToListAsync();
        return rows.Select(row => ParseEvent(row.Payload, row.VisitorId, row.VisitId)).ToList();
    }

    private static RecordedEvent ParseEvent(string payload, Guid visitorId, Guid visitId)
    {
        using var document = System.Text.Json.JsonDocument.Parse(payload);
        var root = document.RootElement;
        return new RecordedEvent(
            root.GetProperty("slug").GetString()!,
            root.GetProperty("source").GetString()!,
            root.GetProperty("targetUrl").GetString()!,
            visitorId,
            visitId
        );
    }

    private sealed record RecordedEvent(
        string Slug, string Source, string TargetUrl, Guid VisitorId, Guid VisitId);
}
