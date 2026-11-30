using System.Security.Claims;
using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace MessageApp.Web.Auth;

public static class UserPrincipal
{
    public static ClaimsPrincipal Create(User user) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, user.Id), new Claim(ClaimTypes.Name, user.Name)],
        CookieAuthenticationDefaults.AuthenticationScheme));

    public static string GetId(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("The user has no id claim.");

    /// <summary>Rejects cookies that outlived their user, such as after a database reset.</summary>
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
        var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id is null || await users.FindAsync(id, context.HttpContext.RequestAborted) is null)
        {
            context.RejectPrincipal();
        }
    }
}
