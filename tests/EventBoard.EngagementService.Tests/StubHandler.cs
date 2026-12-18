using System.Net;
using System.Net.Http.Json;

namespace EventBoard.EngagementService.Tests;

/// <summary>A fake HTTP server for the typed clients. It records every call and answers with whatever the test decides.</summary>
public class StubHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        _respond = respond;
    }

    public List<RecordedCall> Calls { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (Calls)
        {
            Calls.Add(new RecordedCall(request.Method.Method, request.RequestUri!.ToString(), body,
                request.Headers.Authorization?.Scheme));
        }
        return _respond(request);
    }

    public static HttpResponseMessage Json(HttpStatusCode status, object body)
        => new HttpResponseMessage(status) { Content = JsonContent.Create(body) };

    public static HttpResponseMessage Empty(HttpStatusCode status)
        => new HttpResponseMessage(status);
}

public record RecordedCall(string Method, string Url, string? Body, string? AuthScheme);
