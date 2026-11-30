using MessageApp.Core;
using Microsoft.AspNetCore.SignalR;

namespace MessageApp.Web.Hubs;

/// <summary>Lets the caller see expected errors; SignalR hides the message of any other exception.</summary>
public sealed class ChatExceptionFilter : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        try
        {
            return await next(invocationContext);
        }
        catch (ChatException e)
        {
            throw new HubException(e.Message);
        }
    }
}
