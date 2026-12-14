using System.Net;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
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
    public async Task test_DefaultSlug_RedirectsToRootAndRecordsEvent()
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
    public async Task test_OverriddenSlug_RedirectsToTargetUrl()
    {
        var response = await client.GetAsync("/s/dev-null");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Found));
        Assert.That(response.Headers.Location?.ToString(), Is.EqualTo("/dev/null"));

        var productEvent = (await ReadEventsAsync()).Single(e => e.Slug == "dev-null");
        Assert.That(productEvent.TargetUrl, Is.EqualTo("/dev/null"));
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
        var payloads = await db
            .ProductEvents.Where(e => e.Name == "short_link_opened")
            .OrderBy(e => e.RecordedAt)
            .Select(e => e.Payload)
            .ToListAsync();
        return payloads.Select(ParseEvent).ToList();
    }

    private static RecordedEvent ParseEvent(string payload)
    {
        using var document = System.Text.Json.JsonDocument.Parse(payload);
        var root = document.RootElement;
        return new RecordedEvent(
            root.GetProperty("slug").GetString()!,
            root.GetProperty("source").GetString()!,
            root.GetProperty("targetUrl").GetString()!
        );
    }

    private sealed record RecordedEvent(string Slug, string Source, string TargetUrl);
}
