using System.Net;
using Xunit;

namespace SecureBanking.Tests;

public sealed class HomePageTests(AuthFixture application) : IClassFixture<AuthFixture>
{
    [Fact]
    public async Task GetHomePage_ServesHtmlAndLinkedStylesheet()
    {
        using var client = application.CreateBrowser();
        using var response = await client.GetAsync("/");
        
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1>Secure Banking System</h1>", html);
        Assert.Contains("action=\"/api/auth/sign-in\"", html);
        Assert.Contains("href=\"/css/site.css\"", html);
        Assert.Contains("src=\"/js/auth.js\"", html);

        using var stylesheet = await client.GetAsync("/css/site.css");
        Assert.Equal(HttpStatusCode.OK, stylesheet.StatusCode);
        Assert.Equal("text/css", stylesheet.Content.Headers.ContentType?.MediaType);

        using var script = await client.GetAsync("/js/auth.js");
        Assert.Equal(HttpStatusCode.OK, script.StatusCode);
    }
}
