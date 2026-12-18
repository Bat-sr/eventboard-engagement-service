using System.Net.Http.Headers;

namespace EventBoard.EngagementService.Auth;

/// <summary>Adds the service token to every outgoing call of a typed client.</summary>
public class ServiceTokenHandler : DelegatingHandler
{
    private readonly ServiceTokenIssuer _issuer;

    public ServiceTokenHandler(ServiceTokenIssuer issuer)
    {
        _issuer = issuer;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _issuer.GetToken());
        return base.SendAsync(request, cancellationToken);
    }
}
