using System.Net;
using Xunit;

namespace EventBoard.EngagementService.Tests;

public class HealthTests : IClassFixture<TestAppFactory>
{
    private readonly HttpClient _client;

    public HealthTests(TestAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Live_returns_200()
    {
        var response = await _client.GetAsync("/healthz/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ready_reflects_the_database()
    {
        var hasDatabase = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_PG_CONNECTION"));
        var response = await _client.GetAsync("/healthz/ready");
        Assert.Equal(hasDatabase ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Version_returns_version_json()
    {
        var response = await _client.GetAsync("/version");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"version\":\"test\"", body);
    }

    [Fact]
    public async Task User_endpoint_without_token_returns_401()
    {
        var response = await _client.GetAsync("/api/notifications/unread");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Service_token_is_not_accepted_on_user_endpoints()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/notifications/unread");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", TestKeys.ServiceToken());
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
