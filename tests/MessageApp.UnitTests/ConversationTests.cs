using MessageApp.Core.Domain;

namespace MessageApp.UnitTests;

public class ConversationTests
{
    [Fact]
    public void IdFor_EitherOrder_ReturnsSameId() =>
        Assert.Equal(Conversation.IdFor("a", "b"), Conversation.IdFor("b", "a"));

    [Fact]
    public void IdFor_DifferentPairs_ReturnsDifferentIds() =>
        Assert.NotEqual(Conversation.IdFor("a", "b"), Conversation.IdFor("a", "c"));
}
