using System.Net;
using System.Net.Http.Json;
using MessageApp.Core.Models;
using MessageApp.IntegrationTests.Infrastructure;

namespace MessageApp.IntegrationTests.Web;

public sealed class HttpTests(MongoFixture mongo) : IAsyncDisposable
{
    private readonly ChatAppFactory _app = new(mongo);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Home_Anonymous_RedirectsToLogin()
    {
        var response = await _app.CreateAnonymousClient().GetAsync("/", Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    [Theory]
    [InlineData("/api/contacts")]
    [InlineData("/api/conversations")]
    [InlineData("/api/conversations/x/messages")]
    public async Task Api_Anonymous_ReturnsUnauthorized(string url)
    {
        var response = await _app.CreateAnonymousClient().GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ValidName_OpensHome()
    {
        var client = await _app.SignInAsync("Ana");

        Assert.Contains("Ana", await client.GetStringAsync("/", Ct));
    }

    [Fact]
    public async Task Login_InvalidName_ShowsError()
    {
        var response = await ChatAppFactory.PostLoginAsync(_app.CreateAnonymousClient(), "<b>");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Names can only have", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task AddContact_NewName_AppearsInContacts()
    {
        var client = await _app.SignInAsync("Ana");

        await ChatAppFactory.AddContactAsync(client, "Bob");

        var contacts = await client.GetFromJsonAsync<PersonDto[]>("/api/contacts", Ct);
        Assert.Equal("Bob", Assert.Single(contacts!).Name);
    }

    [Fact]
    public async Task AddContact_BeforeTheirFirstSignIn_IsTheSameUser()
    {
        var ana = await _app.SignInAsync("Ana");
        var added = await ChatAppFactory.AddContactAsync(ana, "Bob");
        var bob = await _app.SignInAsync("BOB");

        var anaAsSeenByBob = await ChatAppFactory.AddContactAsync(bob, "ana");
        var again = await ChatAppFactory.AddContactAsync(await _app.SignInAsync("Carl"), "bob");

        Assert.Equal("Ana", anaAsSeenByBob.Name);
        Assert.Equal(added.Id, again.Id);
    }

    [Fact]
    public async Task AddContact_Duplicate_ReturnsProblemDetails()
    {
        var client = await _app.SignInAsync("Ana");
        await ChatAppFactory.AddContactAsync(client, "Bob");

        var response = await client.PostAsJsonAsync("/api/contacts", new { name = "bob" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("already in your contacts", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task AddContact_WithoutAntiforgeryToken_IsRejected()
    {
        var client = await _app.SignInAsync("Ana");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        var response = await client.PostAsJsonAsync("/api/contacts", new { name = "Bob" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<PersonDto[]>("/api/contacts", Ct))!);
    }

    [Fact]
    public async Task RemoveContact_Existing_ThenUnknown()
    {
        var client = await _app.SignInAsync("Ana");
        var bob = await ChatAppFactory.AddContactAsync(client, "Bob");

        var first = await client.DeleteAsync($"/api/contacts/{bob.Id}", Ct);
        var second = await client.DeleteAsync($"/api/contacts/{bob.Id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
    }
}
