using System.Net;
using Xunit;
using static EventBoard.EngagementService.Tests.ApiTestHelpers;

namespace EventBoard.EngagementService.Tests;

/// <summary>Delivery from event-service, the bell, and de-duplication (needs PostgreSQL).</summary>
public class NotificationsFlowTests : IClassFixture<TestAppFactory>
{
    private readonly HttpClient _client;

    public NotificationsFlowTests(TestAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    private static object Item(string userId, string sourceKey, string title = "Hello")
        => new
        {
            userId,
            type = "ApplicationReceived",
            title,
            message = "A message",
            actionUrl = "/MyBoard/Index",
            createdAt = DateTime.Now,
            sourceKey
        };

    private async Task<int> UnreadCountAsync(string token)
    {
        var response = await _client.SendAsync(Request(HttpMethod.Get, "/api/notifications/unread", token));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ReadJsonAsync(response)).GetArrayLength();
    }

    [PostgresFact]
    public async Task Same_source_key_delivered_twice_is_stored_once()
    {
        var userId = "n-user-" + Guid.NewGuid().ToString("N");
        var token = TestKeys.UserToken(userId, userId + "@example.com");
        var key = "events-outbox-" + Guid.NewGuid().ToString("N");

        var first = await _client.SendAsync(Request(HttpMethod.Post, "/internal/notifications", TestKeys.ServiceToken(), new[] { Item(userId, key) }));
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        var second = await _client.SendAsync(Request(HttpMethod.Post, "/internal/notifications", TestKeys.ServiceToken(), new[] { Item(userId, key) }));
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);

        Assert.Equal(1, await UnreadCountAsync(token));
    }

    [PostgresFact]
    public async Task Same_source_key_twice_in_one_batch_is_stored_once()
    {
        var userId = "n-user-" + Guid.NewGuid().ToString("N");
        var token = TestKeys.UserToken(userId, userId + "@example.com");
        var key = "events-outbox-" + Guid.NewGuid().ToString("N");

        var response = await _client.SendAsync(Request(HttpMethod.Post, "/internal/notifications", TestKeys.ServiceToken(),
            new[] { Item(userId, key), Item(userId, key) }));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(1, await UnreadCountAsync(token));
    }

    [PostgresFact]
    public async Task Mark_read_and_mark_all_read_only_touch_the_token_user()
    {
        var userId = "n-user-" + Guid.NewGuid().ToString("N");
        var otherId = "n-other-" + Guid.NewGuid().ToString("N");
        var token = TestKeys.UserToken(userId, userId + "@example.com");
        var otherToken = TestKeys.UserToken(otherId, otherId + "@example.com");

        await _client.SendAsync(Request(HttpMethod.Post, "/internal/notifications", TestKeys.ServiceToken(), new[]
        {
            Item(userId, "k-" + Guid.NewGuid().ToString("N")),
            Item(userId, "k-" + Guid.NewGuid().ToString("N")),
            Item(otherId, "k-" + Guid.NewGuid().ToString("N"))
        }));

        var unread = await _client.SendAsync(Request(HttpMethod.Get, "/api/notifications/unread", token));
        var list = await ReadJsonAsync(unread);
        Assert.Equal(2, list.GetArrayLength());
        var firstId = list[0].GetProperty("id").GetInt32();
        Assert.Equal("ApplicationReceived", list[0].GetProperty("type").GetString());

        // The other user cannot mark my notification: 404, as in the monolith.
        var foreign = await _client.SendAsync(Request(HttpMethod.Post, $"/api/notifications/{firstId}/read", otherToken));
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        var mine = await _client.SendAsync(Request(HttpMethod.Post, $"/api/notifications/{firstId}/read", token));
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Equal(1, await UnreadCountAsync(token));

        var all = await _client.SendAsync(Request(HttpMethod.Post, "/api/notifications/read-all", token));
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Equal(0, await UnreadCountAsync(token));
        Assert.Equal(1, await UnreadCountAsync(otherToken));
    }
}
