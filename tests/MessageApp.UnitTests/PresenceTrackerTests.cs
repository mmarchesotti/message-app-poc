using MessageApp.Core.Services;

namespace MessageApp.UnitTests;

public class PresenceTrackerTests
{
    private readonly PresenceTracker _tracker = new();

    [Fact]
    public void IsOnline_NeverConnected_ReturnsFalse() => Assert.False(_tracker.IsOnline("ana"));

    [Fact]
    public void Connect_OnlyFirstConnection_ReportsComingOnline()
    {
        Assert.True(_tracker.Connect("ana", "tab1"));
        Assert.False(_tracker.Connect("ana", "tab2"));
    }

    [Fact]
    public void Disconnect_WithAnotherTabOpen_StaysOnline()
    {
        _tracker.Connect("ana", "tab1");
        _tracker.Connect("ana", "tab2");

        Assert.False(_tracker.Disconnect("ana", "tab1"));
        Assert.True(_tracker.IsOnline("ana"));
    }

    [Fact]
    public void Disconnect_LastTab_GoesOffline()
    {
        _tracker.Connect("ana", "tab1");

        Assert.True(_tracker.Disconnect("ana", "tab1"));
        Assert.False(_tracker.IsOnline("ana"));
    }

    [Fact]
    public void Disconnect_UnknownConnection_ReturnsFalse() => Assert.False(_tracker.Disconnect("ana", "tab1"));
}
