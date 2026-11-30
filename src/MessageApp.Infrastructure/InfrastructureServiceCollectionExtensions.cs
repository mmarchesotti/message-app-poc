using MessageApp.Core.Abstractions;
using MessageApp.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace MessageApp.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MongoOptions>()
            .Bind(configuration.GetSection(MongoOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IMongoClient>(p =>
            new MongoClient(p.GetRequiredService<IOptions<MongoOptions>>().Value.ConnectionString));
        services.AddSingleton(p => new MongoContext(p.GetRequiredService<IMongoClient>()
            .GetDatabase(p.GetRequiredService<IOptions<MongoOptions>>().Value.Database)));

        services.AddSingleton<IUserRepository, UserRepository>();
        services.AddSingleton<IContactRepository, ContactRepository>();
        services.AddSingleton<IConversationRepository, ConversationRepository>();
        services.AddSingleton<IMessageRepository, MessageRepository>();
        services.AddHostedService<IndexInitializer>();
        return services;
    }

    private sealed class IndexInitializer(MongoContext context) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => context.EnsureIndexesAsync(cancellationToken);
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
