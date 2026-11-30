using MessageApp.Infrastructure;
using MessageApp.IntegrationTests.Infrastructure;
using MongoDB.Driver;
using Testcontainers.MongoDb;

[assembly: AssemblyFixture(typeof(MongoFixture))]

namespace MessageApp.IntegrationTests.Infrastructure;

/// <summary>One MongoDB container for the whole run; each test isolates itself in its own database.</summary>
public sealed class MongoFixture : IAsyncLifetime
{
    private readonly MongoDbContainer _container = new MongoDbBuilder("mongo:8.0").Build();

    public string ConnectionString => _container.GetConnectionString();

    public static string NewDatabaseName() => $"test_{Guid.NewGuid():N}";

    public async Task<MongoContext> CreateContextAsync()
    {
        var context = new MongoContext(new MongoClient(ConnectionString).GetDatabase(NewDatabaseName()));
        await context.EnsureIndexesAsync(TestContext.Current.CancellationToken);
        return context;
    }

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
