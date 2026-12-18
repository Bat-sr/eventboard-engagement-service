using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace EventBoard.EngagementService.Tests;

/// <summary>Small helpers so the flow tests read like a story.</summary>
public static class ApiTestHelpers
{
    public static HttpRequestMessage Request(HttpMethod method, string url, string? token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        return request;
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }
}
