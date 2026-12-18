using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EventBoard.EngagementService.Tests;

/// <summary>Throw-away RSA keys and token helpers for the tests. Nothing here is a real secret.</summary>
public static class TestKeys
{
    public static readonly string InternalKey = new string('k', 48);
    public static readonly string PrivatePath;
    public static readonly string PublicPath;
    private static readonly RSA Rsa;

    static TestKeys()
    {
        Rsa = RSA.Create(2048);
        var dir = Path.Combine(Path.GetTempPath(), "eventboard-test-keys-engagement");
        Directory.CreateDirectory(dir);
        PrivatePath = Path.Combine(dir, "private.pem");
        PublicPath = Path.Combine(dir, "public.pem");
        File.WriteAllText(PrivatePath, Rsa.ExportPkcs8PrivateKeyPem());
        File.WriteAllText(PublicPath, Rsa.ExportSubjectPublicKeyInfoPem());
    }

    /// <summary>A user token like the one user-service issues (RS256, role=user).</summary>
    public static string UserToken(string sub, string name, string stamp = "stamp", TimeSpan? lifetime = null)
    {
        var now = DateTime.UtcNow;
        var expires = now.Add(lifetime ?? TimeSpan.FromMinutes(30));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = "eventboard-user-service",
            Audience = "eventboard-api",
            Claims = new Dictionary<string, object>
            {
                ["sub"] = sub,
                ["name"] = name,
                ["email"] = name,
                ["display_name"] = name,
                ["sstamp"] = stamp,
                ["role"] = "user"
            },
            IssuedAt = now.AddMinutes(-1),
            NotBefore = now.AddMinutes(-1),
            Expires = expires,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(Rsa), SecurityAlgorithms.RsaSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    /// <summary>A service token like the ones the other services create (HS256, role=service).</summary>
    public static string ServiceToken()
    {
        var now = DateTime.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = "eventboard-internal",
            Audience = "eventboard-internal",
            Claims = new Dictionary<string, object>
            {
                ["sub"] = "svc:test",
                ["role"] = "service"
            },
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(InternalKey)), SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
