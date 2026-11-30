using MessageApp.Core.Models;
using MessageApp.Core.Services;
using MessageApp.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MessageApp.Web.Api;

public sealed record AddContactRequest(string? Name);

[ApiController, Authorize, Route("api/contacts")]
public sealed class ContactsController(PeopleService people) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PersonDto>> GetAll(CancellationToken ct) => people.GetContactsAsync(User.GetId(), ct);

    [HttpPost]
    public Task<PersonDto> Add(AddContactRequest request, CancellationToken ct) =>
        people.AddContactAsync(User.GetId(), request.Name, ct);

    [HttpDelete("{userId}")]
    public async Task<IActionResult> Remove(string userId, CancellationToken ct)
    {
        await people.RemoveContactAsync(User.GetId(), userId, ct);
        return NoContent();
    }
}
