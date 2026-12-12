using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace CampusEvents.Tests;

public class AccessTests : IClassFixture<AccessTests.CampusEventsFactory>
{
    private readonly HttpClient _client;

    public AccessTests(CampusEventsFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });
    }

    [Theory]
    [InlineData("/Participant")]
    [InlineData("/Events/Manage")]
    [InlineData("/Registrations/Mine")]
    [InlineData("/Administration")]
    [InlineData("/AdminEvents")]
    public async Task ProtectedPagesRedirectAnonymousUsersToLogin(string path)
    {
        using var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = Assert.IsType<Uri>(response.Headers.Location);
        var redirect = new Uri(_client.BaseAddress!, location);
        Assert.Equal("/Account/Login", redirect.AbsolutePath);
        Assert.Contains("ReturnUrl=", redirect.Query);
    }

    [Fact]
    public async Task LoginPageIsPublic()
    {
        using var response = await _client.GetAsync("/Account/Login");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public sealed class CampusEventsFactory : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureHostConfiguration(config =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        "Server=localhost;Database=CampusEventsTest;Integrated Security=True;Encrypt=False"
                }));

            return base.CreateHost(builder);
        }
    }
}
