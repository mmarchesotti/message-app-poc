using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using MessageApp.Core.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MessageApp.IntegrationTests.Infrastructure;

/// <summary>The real app on an in-memory server, with a database of its own.</summary>
public sealed partial class ChatAppFactory(MongoFixture mongo) : WebApplicationFactory<Program>
{
    private readonly string _database = MongoFixture.NewDatabaseName();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Mongo:ConnectionString", mongo.ConnectionString);
        builder.UseSetting("Mongo:Database", _database);
    }

    public HttpClient CreateAnonymousClient() => CreateClient(new() { AllowAutoRedirect = false });

    public async Task<HttpClient> SignInAsync(string name)
    {
        var client = CreateAnonymousClient();
        var response = await PostLoginAsync(client, name);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);

        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetTokenAsync(client, "/"));
        return client;
    }

    public static async Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string name)
    {
        var token = await GetTokenAsync(client, "/Account/Login");
        return await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = name,
            ["__RequestVerificationToken"] = token,
        }), TestContext.Current.CancellationToken);
    }

    public static async Task<PersonDto> AddContactAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/contacts", new { name }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PersonDto>(TestJson.Options, TestContext.Current.CancellationToken))!;
    }

    /// <summary>Connects to the hub over WebSockets with the cookie of a freshly signed-in user.</summary>
    public async Task<ChatConnection> ConnectAsync(string name)
    {
        var login = await PostLoginAsync(CreateAnonymousClient(), name);
        var cookie = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(".AspNetCore.Cookies", StringComparison.Ordinal)).Split(';')[0];

        var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, "/hubs/chat"), HttpTransportType.WebSockets, options =>
            {
                options.SkipNegotiation = true;
                options.WebSocketFactory = async (context, ct) =>
                {
                    var client = Server.CreateWebSocketClient();
                    client.ConfigureRequest = request => request.Headers.Cookie = cookie;
                    return await client.ConnectAsync(context.Uri, ct);
                };
            })
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(
                new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)))
            .Build();

        var connection = new ChatConnection(hub);
        await hub.StartAsync(TestContext.Current.CancellationToken);
        return connection;
    }

    private static async Task<string> GetTokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url, TestContext.Current.CancellationToken);
        return TokenField().Match(html).Groups[1].Value;
    }

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)""")]
    private static partial Regex TokenField();
}
