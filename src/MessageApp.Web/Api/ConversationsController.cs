using MessageApp.Core.Models;
using MessageApp.Core.Services;
using MessageApp.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MessageApp.Web.Api;

[ApiController, Authorize, Route("api/conversations")]
public sealed class ConversationsController(ChatService chat) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ConversationDto>> GetAll(CancellationToken ct) => chat.GetConversationsAsync(User.GetId(), ct);

    [HttpGet("{partnerId}/messages")]
    public Task<MessagePageDto> GetMessages(string partnerId, string? before, CancellationToken ct) =>
        chat.GetMessagesAsync(User.GetId(), partnerId, before, ct);
}
