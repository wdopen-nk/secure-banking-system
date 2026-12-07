using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace SecureBanking.Tests;

public sealed class HomePageTests(WebApplicationFactory<Program> application)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task GetHomePage_ServesHtmlAndLinkedStylesheet()
    {
        using var client = application.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1>Secure Banking System</h1>", html);
        Assert.Contains("href=\"/css/site.css\"", html);

        using var stylesheet = await client.GetAsync("/css/site.css");

        Assert.Equal(HttpStatusCode.OK, stylesheet.StatusCode);
        Assert.Equal("text/css", stylesheet.Content.Headers.ContentType?.MediaType);
    }
}
