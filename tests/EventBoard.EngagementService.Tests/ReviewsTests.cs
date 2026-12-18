using System.Net;
using Xunit;
using static EventBoard.EngagementService.Tests.ApiTestHelpers;

namespace EventBoard.EngagementService.Tests;

/// <summary>Reviews with fake event-service and user-service (needs PostgreSQL).</summary>
public class ReviewsTests : IClassFixture<TestAppFactory>
{
    private readonly TestAppFactory _factory;
    private readonly HttpClient _client;

    public ReviewsTests(TestAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static string NewId(string prefix) => prefix + Guid.NewGuid().ToString("N");

    private async Task<System.Text.Json.JsonElement> PostJsonAsync(string url, string token, object body, HttpMethod? method = null)
        => await ReadJsonAsync(await _client.SendAsync(Request(method ?? HttpMethod.Post, url, token, body)));

    [PostgresFact]
    public async Task Direct_review_is_saved_listed_and_notifies_the_reviewee()
    {
        var reviewer = NewId("r-");
        var reviewee = NewId("e-");
        var token = TestKeys.UserToken(reviewer, reviewer + "@example.com");

        var result = await PostJsonAsync("/api/reviews", token,
            new { postId = (int?)null, revieweeId = reviewee, revieweeName = "Reviewee", rating = 5, comment = "great", isAnonymous = false });
        Assert.True(result.GetProperty("success").GetBoolean());

        var list = await ReadJsonAsync(await _client.SendAsync(Request(HttpMethod.Get, "/api/reviews?revieweeId=" + reviewee, token)));
        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal("User " + reviewer, list[0].GetProperty("reviewerName").GetString());

        var revieweeToken = TestKeys.UserToken(reviewee, reviewee + "@example.com");
        var bell = await ReadJsonAsync(await _client.SendAsync(Request(HttpMethod.Get, "/api/notifications/unread", revieweeToken)));
        Assert.Equal("ReviewReceived", bell[0].GetProperty("type").GetString());
        Assert.Contains("5-star", bell[0].GetProperty("message").GetString());

        // A second direct review of the same person is refused.
        var again = await PostJsonAsync("/api/reviews", token,
            new { postId = (int?)null, revieweeId = reviewee, revieweeName = "Reviewee", rating = 4, comment = "", isAnonymous = false });
        Assert.False(again.GetProperty("success").GetBoolean());
        Assert.Equal("You have already reviewed this user", again.GetProperty("error").GetString());
    }

    [PostgresFact]
    public async Task Anonymous_review_hides_the_name_and_can_be_updated()
    {
        var reviewer = NewId("r-");
        var reviewee = NewId("e-");
        var token = TestKeys.UserToken(reviewer, reviewer + "@example.com");

        await PostJsonAsync("/api/reviews", token,
            new { postId = 0, revieweeId = reviewee, revieweeName = "Reviewee", rating = 3, comment = "ok", isAnonymous = true });

        var update = await PostJsonAsync("/api/reviews/profile", token,
            new { revieweeId = reviewee, rating = 4, comment = "better", isAnonymous = true }, HttpMethod.Put);
        Assert.True(update.GetProperty("success").GetBoolean());

        var list = await ReadJsonAsync(await _client.SendAsync(Request(HttpMethod.Get, "/api/reviews?revieweeId=" + reviewee, token)));
        Assert.Equal("Anonymous User", list[0].GetProperty("reviewerName").GetString());
        Assert.Equal(4, list[0].GetProperty("rating").GetInt32());
    }

    [PostgresFact]
    public async Task Post_review_needs_the_activity_to_be_in_the_past()
    {
        var reviewer = NewId("r-");
        var reviewee = NewId("e-");
        var token = TestKeys.UserToken(reviewer, reviewer + "@example.com");
        var body = new { postId = 7, revieweeId = reviewee, revieweeName = "Reviewee", rating = 5, comment = "", isAnonymous = false };

        _factory.PostActivityDate = DateTime.Now.AddDays(3);
        var early = await PostJsonAsync("/api/reviews", token, body);
        Assert.False(early.GetProperty("success").GetBoolean());
        Assert.Equal("Reviews are only available after the activity has taken place.", early.GetProperty("error").GetString());

        _factory.PostActivityDate = DateTime.Now.AddDays(-1);
        var ok = await PostJsonAsync("/api/reviews", token, body);
        Assert.True(ok.GetProperty("success").GetBoolean());

        var duplicate = await PostJsonAsync("/api/reviews", token, body);
        Assert.Equal("You have already reviewed this person for this post", duplicate.GetProperty("error").GetString());
    }

    [PostgresFact]
    public async Task Review_of_a_missing_post_says_post_not_found()
    {
        var reviewer = NewId("r-");
        var token = TestKeys.UserToken(reviewer, reviewer + "@example.com");

        _factory.PostExists = false;
        try
        {
            var result = await PostJsonAsync("/api/reviews", token,
                new { postId = 999, revieweeId = NewId("e-"), revieweeName = "X", rating = 5, comment = "", isAnonymous = false });
            Assert.False(result.GetProperty("success").GetBoolean());
            Assert.Equal("Post not found", result.GetProperty("error").GetString());
        }
        finally
        {
            _factory.PostExists = true;
        }
    }

    [PostgresFact]
    public async Task Rating_out_of_range_and_self_review_are_refused()
    {
        var reviewer = NewId("r-");
        var token = TestKeys.UserToken(reviewer, reviewer + "@example.com");

        var bad = await PostJsonAsync("/api/reviews", token,
            new { postId = 0, revieweeId = NewId("e-"), revieweeName = "X", rating = 9, comment = "", isAnonymous = false });
        Assert.Equal("Rating must be between 1 and 5", bad.GetProperty("error").GetString());

        var self = await PostJsonAsync("/api/reviews", token,
            new { postId = 0, revieweeId = reviewer, revieweeName = "Me", rating = 5, comment = "", isAnonymous = false });
        Assert.Equal("You cannot review yourself", self.GetProperty("error").GetString());
    }
}
