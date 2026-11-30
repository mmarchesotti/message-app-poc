using MessageApp.Core;
using MessageApp.Core.Domain;

namespace MessageApp.UnitTests;

public class PeopleServiceTests : ServiceTestBase
{
    [Fact]
    public async Task SignInAsync_ValidName_LooksUpNormalizedName()
    {
        var ana = User(Ana, "Ana");
        Users.GetOrCreateAsync("Ana", "ANA", Ct).Returns(ana);

        Assert.Same(ana, await People.SignInAsync(" Ana ", Ct));
    }

    [Fact]
    public async Task AddContactAsync_NewContact_ReturnsPersonWithPresence()
    {
        Users.GetOrCreateAsync("Bob", "BOB", Ct).Returns(User(Bob, "Bob"));
        Contacts.AddAsync(Ana, Bob, Ct).Returns(true);
        Presence.Connect(Bob, "tab");

        var contact = await People.AddContactAsync(Ana, "Bob", Ct);

        Assert.Equal((Bob, "Bob", true, true), (contact.Id, contact.Name, contact.IsOnline, contact.IsContact));
    }

    [Fact]
    public async Task AddContactAsync_OwnName_ThrowsAndAddsNothing()
    {
        Users.GetOrCreateAsync("Ana", "ANA", Ct).Returns(User(Ana, "Ana"));

        await Assert.ThrowsAsync<InvalidInputException>(() => People.AddContactAsync(Ana, "Ana", Ct));

        await Contacts.DidNotReceiveWithAnyArgs().AddAsync(default!, default!, Ct);
    }

    [Fact]
    public async Task AddContactAsync_ExistingContact_Throws()
    {
        Users.GetOrCreateAsync("Bob", "BOB", Ct).Returns(User(Bob, "Bob"));
        Contacts.AddAsync(Ana, Bob, Ct).Returns(false);

        await Assert.ThrowsAsync<InvalidInputException>(() => People.AddContactAsync(Ana, "Bob", Ct));
    }

    [Fact]
    public async Task RemoveContactAsync_UnknownContact_Throws() =>
        await Assert.ThrowsAsync<NotFoundException>(() => People.RemoveContactAsync(Ana, Bob, Ct));

    [Fact]
    public async Task GetContactsAsync_SortsByNameIgnoringCase()
    {
        Users.FindManyAsync(default!, Ct).ReturnsForAnyArgs([User("1", "carl"), User("2", "Bob"), User("3", "ana")]);

        var contacts = await People.GetContactsAsync(Ana, Ct);

        Assert.Equal(["ana", "Bob", "carl"], contacts.Select(c => c.Name));
    }

    [Fact]
    public async Task GetAudienceAsync_ContactWhoIsAlsoPartner_IsListedOnce()
    {
        Contacts.GetOwnerIdsAsync(Ana, Ct).Returns([Bob, "carl-id"]);
        Conversations.GetForUserAsync(Ana, Ct).Returns(
        [
            new Conversation { Id = "c", ParticipantIds = [Ana, Bob], LastMessageId = "1", LastMessageAt = Now },
        ]);

        Assert.Equal([Bob, "carl-id"], await People.GetAudienceAsync(Ana, Ct));
    }

    [Fact]
    public async Task RecordLastSeenAsync_StoresCurrentTime()
    {
        var presence = await People.RecordLastSeenAsync(Ana, Ct);

        await Users.Received(1).SetLastSeenAsync(Ana, Now, Ct);
        Assert.Equal(Now, presence.LastSeenAt);
    }
}
