using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

namespace EventBoard.EngagementService.Tests;

/// <summary>/internal/* is for other services only: no token = 401, a user token = 403, a service token = allowed.</summary>
public class InternalAuthTests : IClassFixture<TestAppFactory>
{
    private readonly HttpClient _client;

    public InternalAuthTests(TestAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    private HttpRequestMessage Post(string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/internal/notifications")
        {
            Content = JsonContent.Create(new object[0])
        };
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    [Fact]
    public async Task Internal_notifications_without_a_token_returns_401()
    {
        var response = await _client.SendAsync(Post(null));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Internal_notifications_with_a_user_token_returns_403()
    {
        var response = await _client.SendAsync(Post(TestKeys.UserToken("u1", "u1@example.com")));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [PostgresFact]
    public async Task Internal_notifications_with_a_service_token_returns_204()
    {
        var response = await _client.SendAsync(Post(TestKeys.ServiceToken()));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
