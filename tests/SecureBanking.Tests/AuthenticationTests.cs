using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecureBanking.Web.Data;
using Xunit;

namespace SecureBanking.Tests;

public sealed class AuthenticationTests(AuthFixture app) : IClassFixture<AuthFixture>
{
    private const string Password = "Demo-only!123";

    [Fact]
    public async Task GuestCannotOpenProtectedPageOrSession()
    {
        using var browser = app.CreateBrowser();
        using var page = await browser.GetAsync("/account");
        using var session = await browser.GetAsync("/api/auth/session");
        using var directFile = await browser.GetAsync("/pages/Account.html");

        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Equal("/", page.Headers.Location?.AbsolutePath);
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, directFile.StatusCode);
    }

    [Fact]
    public async Task UserCanRegisterSignInOpenProtectedPageAndSignOut()
    {
        const string email = "roundtrip@example.test";

        using var registrationBrowser = app.CreateBrowser();
        using var registration = await PostAsync(registrationBrowser, "/register", new { email, password = Password });

        Assert.Equal(HttpStatusCode.NoContent, registration.StatusCode);

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
            var savedUser = await db.Users.SingleAsync(user => user.Email == email);

            Assert.False(string.IsNullOrEmpty(savedUser.PasswordHash));
            Assert.NotEqual(Password, savedUser.PasswordHash);
        }

        using var browser = app.CreateBrowser();
        using var signedIn = await PostAsync(browser, "/sign-in", new { email, password = Password });

        Assert.Equal(HttpStatusCode.NoContent, signedIn.StatusCode);
        Assert.Contains(signedIn.Headers.GetValues("Set-Cookie"), cookie =>
            cookie.StartsWith("__Host-SecureBanking=", StringComparison.Ordinal) &&
            cookie.Contains("; secure", StringComparison.OrdinalIgnoreCase) &&
            cookie.Contains("; httponly", StringComparison.OrdinalIgnoreCase));

        using var account = await browser.GetAsync("/account");
        Assert.Equal(HttpStatusCode.OK, account.StatusCode);
        Assert.True(account.Headers.CacheControl?.NoStore);

        var accountHtml = await account.Content.ReadAsStringAsync();
        Assert.Contains("<h1>Your account</h1>", accountHtml);
        Assert.Contains("action=\"/api/auth/sign-out\"", accountHtml);

        using var session = await browser.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);

        var profile = await session.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Equal(email, profile?.Email);

        using var signedOut = await PostAsync(browser, "/sign-out");
        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);

        using var expiredSession = await browser.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.Unauthorized, expiredSession.StatusCode);
    }

    [Fact]
    public async Task RegistrationRejectsInvalidDetailsAndDuplicateEmail()
    {
        const string email = "duplicate@example.test";

        using var browser = app.CreateBrowser();
        using var invalidEmail = await PostAsync(browser, "/register", new { email = "invalid", password = Password });
        using var weakPassword = await PostAsync(browser, "/register", new { email, password = "weak" });
        using var first = await PostAsync(browser, "/register", new { email, password = Password });
        using var duplicate = await PostAsync(browser, "/register", new { email = email.ToUpperInvariant(), password = Password });

        Assert.Equal(HttpStatusCode.BadRequest, invalidEmail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, weakPassword.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.DoesNotContain(email, await duplicate.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FailedSignInLocksTheUserOutTemporarily()
    {
        const string email = "lockout@example.test";

        using var browser = app.CreateBrowser();
        using var registered = await PostAsync(browser, "/register", new { email, password = Password });

        Assert.Equal(HttpStatusCode.NoContent, registered.StatusCode);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var rejected = await PostAsync(browser, "/sign-in", new { email, password = "incorrect" });
            Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        }

        using var lockedOut = await PostAsync(browser, "/sign-in", new { email, password = Password });

        Assert.Equal(HttpStatusCode.Unauthorized, lockedOut.StatusCode);
        Assert.Contains("Email or password is incorrect.", await lockedOut.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AuthenticationWritesRequireAntiforgeryTokens()
    {
        const string email = "antiforgery@example.test";
        var credentials = new { email, password = Password };

        using var browser = app.CreateBrowser();
        using var uncheckedRegistration = await browser.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.BadRequest, uncheckedRegistration.StatusCode);

        using var registration = await PostAsync(browser, "/register", credentials);
        Assert.Equal(HttpStatusCode.NoContent, registration.StatusCode);

        using var uncheckedSignIn = await browser.PostAsJsonAsync("/api/auth/sign-in", credentials);
        Assert.Equal(HttpStatusCode.BadRequest, uncheckedSignIn.StatusCode);

        using var signIn = await PostAsync(browser, "/sign-in", credentials);
        Assert.Equal(HttpStatusCode.NoContent, signIn.StatusCode);

        using var uncheckedSignOut = await browser.PostAsync("/api/auth/sign-out", null);
        Assert.Equal(HttpStatusCode.BadRequest, uncheckedSignOut.StatusCode);

        using var session = await browser.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string path, object? body = null)
    {
        var csrf = await browser.GetFromJsonAsync<CsrfResponse>("/api/auth/csrf");
        Assert.False(string.IsNullOrEmpty(csrf?.RequestToken));

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/auth{path}");
        request.Headers.Add("X-CSRF-TOKEN", csrf.RequestToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await browser.SendAsync(request);
    }

    private sealed record CsrfResponse(string RequestToken);
    private sealed record SessionResponse(string Email);
}
