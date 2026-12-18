using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EventBoard.EngagementService.Auth;

/// <summary>Creates the short-lived service tokens (HS256, role=service). The token is cached until 1 minute before it expires.</summary>
public class ServiceTokenIssuer
{
    private readonly SigningCredentials _credentials;
    private readonly string _serviceName;
    private readonly object _lock = new();
    private string? _token;
    private DateTime _expiresUtc = DateTime.MinValue;

    public ServiceTokenIssuer(IConfiguration config)
    {
        var key = config["InternalAuth:Key"];
        if (string.IsNullOrEmpty(key) || key.Length < 32)
            throw new InvalidOperationException("InternalAuth:Key must be at least 32 characters (env var InternalAuth__Key).");

        _serviceName = config["InternalAuth:ServiceName"] ?? throw new InvalidOperationException("InternalAuth:ServiceName is not set.");
        _credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);
    }

    public string GetToken()
    {
        lock (_lock)
        {
            if (_token != null && _expiresUtc > DateTime.UtcNow.AddMinutes(1))
                return _token;

            var now = DateTime.UtcNow;
            var expires = now.AddMinutes(5);
            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = JwtSetup.InternalIssuer,
                Audience = JwtSetup.InternalAudience,
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = "svc:" + _serviceName,
                    ["role"] = "service"
                },
                IssuedAt = now,
                NotBefore = now,
                Expires = expires,
                SigningCredentials = _credentials
            };

            _token = new JsonWebTokenHandler().CreateToken(descriptor);
            _expiresUtc = expires;
            return _token;
        }
    }
}
