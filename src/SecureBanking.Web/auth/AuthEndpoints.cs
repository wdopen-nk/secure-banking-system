using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

namespace SecureBanking.Web.Auth;

internal static class AuthEndpoints
{
    private const int MaxPasswordLength = 128;
    private static readonly EmailAddressAttribute EmailValidator = new();

    public static void Map(WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapGet("/csrf", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new { requestToken = tokens.RequestToken });
        });

        auth.MapGet("/session", GetSession).RequireAuthorization();

        var forms = auth.MapGroup("").AddEndpointFilter(ValidateAntiforgeryAsync);

        forms.MapPost("/register", RegisterAsync);
        forms.MapPost("/sign-in", SignInAsync);
        forms.MapPost("/sign-out", SignOutAsync).RequireAuthorization();

        var accountPage = Path.Combine(app.Environment.ContentRootPath, "pages", "Account.html");

        app.MapGet("/account", (HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return Results.File(accountPage, "text/html; charset=utf-8");
            })
            .RequireAuthorization();
    }

    private static async ValueTask<object?> ValidateAntiforgeryAsync(
        EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var context = invocation.HttpContext;
        var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();

        if (!await antiforgery.IsRequestValidAsync(context))
        {
            return Results.Problem(
                title: "The form session expired. Please try again.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        return await next(invocation);
    }

    private static async Task<IResult> RegisterAsync(Credentials credentials, UserManager<IdentityUser> users)
    {
        var email = credentials.Email?.Trim();

        if (email is null || email.Length > 254 || !EmailValidator.IsValid(email))
        {
            return Results.Problem(title: "Enter a valid email address.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrEmpty(credentials.Password) || credentials.Password.Length > MaxPasswordLength)
        {
            return Results.Problem(title: "Enter a password of up to 128 characters.", statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await users.CreateAsync(new IdentityUser { UserName = email, Email = email }, credentials.Password);

        if (result.Succeeded)
        {
            return Results.NoContent();
        }

        var passwordErrors = result.Errors
            .Where(error => error.Code.StartsWith("Password", StringComparison.Ordinal))
            .Select(error => error.Description)
            .ToArray();

        var message = passwordErrors.Length > 0
            ? string.Join(" ", passwordErrors)
            : "Unable to register with those details.";

        return Results.Problem(title: message, statusCode: StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> SignInAsync(Credentials credentials, SignInManager<IdentityUser> signIn)
    {
        var email = credentials.Email?.Trim();

        if (email is not null && email.Length <= 254 && EmailValidator.IsValid(email) &&
            !string.IsNullOrEmpty(credentials.Password) && credentials.Password.Length <= MaxPasswordLength)
        {
            var result = await signIn.PasswordSignInAsync(
                email, credentials.Password, isPersistent: false, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                return Results.NoContent();
            }
        }

        return Results.Problem(title: "Email or password is incorrect.", statusCode: StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> SignOutAsync(SignInManager<IdentityUser> signIn)
    {
        await signIn.SignOutAsync();
        return Results.NoContent();
    }

    private static IResult GetSession(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new { email = context.User.Identity?.Name ?? string.Empty });
    }

    private sealed record Credentials(string? Email, string? Password);
}
