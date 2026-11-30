using System.ComponentModel.DataAnnotations;
using MessageApp.Core;
using MessageApp.Core.Services;
using MessageApp.Web.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace MessageApp.Web.Controllers;

public sealed class LoginModel
{
    [Required(ErrorMessage = "Enter a name."), StringLength(UserName.MaxLength)]
    public string? Name { get; set; }
}

public sealed class AccountController(PeopleService people) : Controller
{
    [HttpGet]
    public IActionResult Login() =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new LoginModel());

    [HttpPost]
    public async Task<IActionResult> Login(LoginModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var user = await people.SignInAsync(model.Name, ct);
            await HttpContext.SignInAsync(UserPrincipal.Create(user), new AuthenticationProperties { IsPersistent = true });
            return RedirectToAction("Index", "Home");
        }
        catch (InvalidInputException e)
        {
            ModelState.AddModelError(nameof(model.Name), e.Message);
            return View(model);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }
}
