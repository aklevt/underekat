using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Infrastructure;
using UnderEkat.Api.Tests.TestSupport;

namespace UnderEkat.Api.Tests.Collections;

[TestFixture]
public class CollectionIntegrationTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(
        JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(
            JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) }
    };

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
    public void SetUp() => client = factory.CreateCookiedClient();

    [TearDown]
    public void TearDown() => client.Dispose();

    [Test]
    public async Task test_ChangeVisibility_ConcurrentPlaceCreation()
    {
        for (var i = 0; i < 20; i++)
        {
            var owner = await RegisterAndLoginAsync();
            var collectionId = await CreateCollectionAsync(owner);

            var visibilityTask = ChangeVisibilityAsync(collectionId, true, owner);
            var placeTask = CreatePlaceAsync(owner, collectionId);
            await Task.WhenAll(visibilityTask, placeTask);

            Assert.That(visibilityTask.Result, Is.EqualTo(HttpStatusCode.NoContent), i.ToString());
            Assert.That(placeTask.Result, Is.EqualTo(HttpStatusCode.Created), i.ToString());

            var response = await client.GetAsync("/api/v1/collections/" + collectionId);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), i.ToString());
            var collection = await response.Content.ReadFromJsonAsync<CollectionResponse>(JsonOptions);
            Assert.That(collection!.Places, Has.Length.EqualTo(1), i.ToString());

            var place = collection.Places[0];
            Assert.That(place.IsDeleted, Is.False, i.ToString());
            Assert.That(place.IsUnavailable, Is.False, i.ToString());
            Assert.That(place.Place, Is.Not.Null, i.ToString());
        }
    }

    [Test]
    public async Task test_CreatePersonalPlace_StrangerCollection()
    {
        var owner = await RegisterAndLoginAsync();
        var collectionId = await CreateCollectionAsync(owner);

        var stranger = await RegisterAndLoginAsync();
        var status = await CreatePlaceAsync(stranger, collectionId);

        Assert.That(status, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task test_Save_OtherPublicCollection_ReturnsNoContent()
    {
        var owner = await RegisterAndLoginAsync();
        var collectionId = await CreateCollectionAsync(owner);
        Assert.That(await CreatePlaceAsync(owner, collectionId), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await ChangeVisibilityAsync(collectionId, true, owner), Is.EqualTo(HttpStatusCode.NoContent));

        await RegisterAndLoginAsync();

        var response = await SendAsync(HttpMethod.Put, "/api/v1/collections/saved/" + collectionId, null);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    [Test]
    public async Task test_DeletePersonal_Idempotent_ReturnsNoContent()
    {
        var owner = await RegisterAndLoginAsync();
        var collectionId = await CreateCollectionAsync(owner);

        var first = await SendAsync(HttpMethod.Delete, "/api/v1/collections/mine/" + collectionId, null);
        var second = await SendAsync(HttpMethod.Delete, "/api/v1/collections/mine/" + collectionId, null);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    private async Task ApplyMigrationsAsync()
    {
        var options = new DbContextOptionsBuilder<UnderEkatDbContext>()
            .UseNpgsql(postgres.ConnectionString)
            .Options;
        await using var db = new UnderEkatDbContext(options);
        await db.Database.MigrateAsync();
    }

    /// <summary>
    /// Создает пользователя, выполняет вход и возвращает id пользователя
    /// </summary>
    private async Task<Guid> RegisterAndLoginAsync()
    {
        var login = "user_" + Guid.NewGuid().ToString("N")[..10];
        var password = "sample password";

        var register = await SendAsync(HttpMethod.Post, "/api/v1/auth/register",
            new { login, password });
        Assert.That(register.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var user = await register.Content.ReadFromJsonAsync<UserResponse>(JsonOptions);
        var userId = user!.Id;

        var loginResponse = await SendAsync(HttpMethod.Post, "/api/v1/auth/login",
            new { login, password });
        Assert.That(loginResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        return userId;
    }

    private async Task<Guid> CreateCollectionAsync(Guid ownerId)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/v1/collections/mine",
            new CreateCollectionRequest("Collection"));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var collection = await response.Content.ReadFromJsonAsync<CollectionResponse>(JsonOptions);
        return collection!.Id;
    }

    private async Task<HttpStatusCode> ChangeVisibilityAsync(Guid id, bool isPublic, Guid ownerId)
    {
        var response = await SendAsync(HttpMethod.Patch, "/api/v1/collections/mine/" + id + "/visibility",
            new { isPublic });
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> CreatePlaceAsync(Guid ownerId, Guid collectionId)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/v1/places/mine", new
        {
            name = "My place",
            latitude = 56.83,
            longitude = 60.60,
            collectionId
        });
        return response.StatusCode;
    }

    /// <summary>
    /// Отправляет запрос с CSRF-токеном и сохраняет cookie клиента
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body)
    {
        var csrf = await GetCsrfTokenAsync();
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        return await client.SendAsync(request);
    }

    private async Task<string> GetCsrfTokenAsync()
    {
        var response = await client.GetAsync("/api/v1/auth/csrf");
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<CsrfTokenResponse>(JsonOptions);
        return token!.Token;
    }
}