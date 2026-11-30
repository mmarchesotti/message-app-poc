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

    private static async Task<string> GetTokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url, TestContext.Current.CancellationToken);
        return TokenField().Match(html).Groups[1].Value;
    }

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)""")]
    private static partial Regex TokenField();
}
