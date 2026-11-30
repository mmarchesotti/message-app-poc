using System.Text.Json;
using System.Text.Json.Serialization;
using MessageApp.Core.Services;
using MessageApp.Infrastructure;
using MessageApp.Web.Api;
using MessageApp.Web.Auth;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

services.AddInfrastructure(builder.Configuration);
services.AddSingleton(TimeProvider.System);
services.AddSingleton<PresenceTracker>();
services.AddSingleton<PeopleService>();
services.AddSingleton<ChatService>();

services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.ExpireTimeSpan = TimeSpan.FromDays(30);
    options.Events.OnValidatePrincipal = UserPrincipal.ValidateAsync;
});

var enumsAsText = new JsonStringEnumConverter(JsonNamingPolicy.CamelCase);
services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(enumsAsText));
services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
services.AddProblemDetails();
services.AddExceptionHandler<ChatExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    SuppressDiagnosticsCallback = context => context.Exception is MessageApp.Core.ChatException,
});

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}").WithStaticAssets();

app.Run();

/// <summary>Public so that the integration tests can host the app.</summary>
public partial class Program;
