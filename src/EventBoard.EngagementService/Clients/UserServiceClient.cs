using System.Net;
using EventBoard.EngagementService.Contracts;

namespace EventBoard.EngagementService.Clients;

/// <summary>Asks user-service about a user. The call carries a service token (see ServiceTokenHandler).</summary>
public class UserServiceClient
{
    private readonly HttpClient _http;

    public UserServiceClient(HttpClient http)
    {
        _http = http;
    }

    /// <summary>Returns null when the user does not exist. Throws DependencyUnavailableException when user-service is down.</summary>
    public async Task<UserProfileDto?> GetUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _http.GetAsync("api/users/" + Uri.EscapeDataString(userId), cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<UserProfileDto>(cancellationToken: cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new DependencyUnavailableException("user-service", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependencyUnavailableException("user-service", ex);
        }
    }
}
