using System.Security.Claims;
using MessageApp.Web.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;

namespace MessageApp.UnitTests;

public class ChatHubTests : ServiceTestBase
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnConnectedAsync_AbortsOnlyWhileServerIsStopping(bool isStopping)
    {
        var lifetime = Substitute.For<IHostApplicationLifetime>();
        lifetime.ApplicationStopping.Returns(new CancellationToken(canceled: isStopping));
        var context = Substitute.For<HubCallerContext>();
        context.ConnectionId.Returns("tab");
        context.User.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Ana)])));
        Messages.MarkAllDeliveredAsync(default!, default, Ct).ReturnsForAnyArgs([]);
        using var hub = new ChatHub(Chat, People, Presence, lifetime)
        {
            Context = context,
            Clients = Substitute.For<IHubCallerClients<IChatClient>>(),
        };

        await hub.OnConnectedAsync();

        context.Received(isStopping ? 1 : 0).Abort();
        Assert.Equal(!isStopping, Presence.IsOnline(Ana));
    }
}
