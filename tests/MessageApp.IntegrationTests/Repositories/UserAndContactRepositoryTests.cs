using MessageApp.Infrastructure.Repositories;
using MessageApp.IntegrationTests.Infrastructure;

namespace MessageApp.IntegrationTests.Repositories;

public class UserAndContactRepositoryTests(MongoFixture mongo)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetOrCreateAsync_ConcurrentCallsWithSameName_ReturnOneUser()
    {
        var users = new UserRepository(await mongo.CreateContextAsync());

        var created = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => users.GetOrCreateAsync("Ana", "ANA", Ct)));

        Assert.Single(created.Select(u => u.Id).Distinct());
    }

    [Fact]
    public async Task SetLastSeenAsync_ExistingUser_IsPersisted()
    {
        var users = new UserRepository(await mongo.CreateContextAsync());
        var user = await users.GetOrCreateAsync("Ana", "ANA", Ct);
        var at = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        await users.SetLastSeenAsync(user.Id, at, Ct);

        Assert.Equal(at, (await users.FindAsync(user.Id, Ct))!.LastSeenAt);
    }

    [Fact]
    public async Task AddAsync_SameContactTwice_AddsOnlyOnce()
    {
        var contacts = new ContactRepository(await mongo.CreateContextAsync());

        Assert.True(await contacts.AddAsync("ana", "bob", Ct));
        Assert.False(await contacts.AddAsync("ana", "bob", Ct));

        Assert.Equal(["bob"], await contacts.GetContactIdsAsync("ana", Ct));
    }

    [Fact]
    public async Task AddAsync_Contact_IsOneDirectional()
    {
        var contacts = new ContactRepository(await mongo.CreateContextAsync());

        await contacts.AddAsync("ana", "bob", Ct);

        Assert.Empty(await contacts.GetContactIdsAsync("bob", Ct));
        Assert.Equal(["ana"], await contacts.GetOwnerIdsAsync("bob", Ct));
    }

    [Fact]
    public async Task RemoveAsync_ExistingContact_RemovesIt()
    {
        var contacts = new ContactRepository(await mongo.CreateContextAsync());
        await contacts.AddAsync("ana", "bob", Ct);

        Assert.True(await contacts.RemoveAsync("ana", "bob", Ct));

        Assert.Empty(await contacts.GetContactIdsAsync("ana", Ct));
    }
}
