using System.Net.Http.Json;
using Xunit;

namespace SecureBanking.Tests;

internal static class ApiTestRequests
{
    public static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string path, object? body = null)
    {
        var csrf = await browser.GetFromJsonAsync<CsrfResponse>("/api/auth/csrf");
        Assert.False(string.IsNullOrEmpty(csrf?.RequestToken));

        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("X-CSRF-TOKEN", csrf.RequestToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await browser.SendAsync(request);
    }

    private sealed record CsrfResponse(string RequestToken);
}
