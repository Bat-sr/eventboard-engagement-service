using System.Net;
using EventBoard.EngagementService.Contracts;

namespace EventBoard.EngagementService.Clients;

/// <summary>Talks to event-service. Every call carries a service token (see ServiceTokenHandler).</summary>
public class EventServiceClient
{
    private readonly HttpClient _http;

    public EventServiceClient(HttpClient http)
    {
        _http = http;
    }

    /// <summary>Returns null when the post does not exist. Throws DependencyUnavailableException when event-service is down.</summary>
    public async Task<PostSummaryDto?> GetPostSummaryAsync(int postId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _http.GetAsync($"internal/posts/{postId}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<PostSummaryDto>(cancellationToken: cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new DependencyUnavailableException("event-service", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependencyUnavailableException("event-service", ex);
        }
    }

    /// <summary>Asks event-service to mark all posts whose deadline has passed as "Expired". Returns how many it changed.</summary>
    public async Task<int> ExpireDuePostsAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _http.PostAsync("internal/posts/expire-due", null, cancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ExpireDueResponse>(cancellationToken: cancellationToken);
        return body?.Expired ?? 0;
    }

    private class ExpireDueResponse
    {
        public int Expired { get; set; }
    }
}
