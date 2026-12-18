using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace EventBoard.EngagementService.Auth;

/// <summary>
/// Token validation shared by the three APIs (same file in each repo, only the namespace differs).
/// User tokens: RS256, signed by user-service, checked here with the PUBLIC key only.
/// Service tokens: HS256, signed with the internal key, used for service-to-service calls.
/// </summary>
public static class JwtSetup
{
    public const string UserScheme = "User";
    public const string ServiceScheme = "Service";
    public const string UserIssuer = "eventboard-user-service";
    public const string UserAudience = "eventboard-api";
    public const string InternalIssuer = "eventboard-internal";
    public const string InternalAudience = "eventboard-internal";

    public static IServiceCollection AddEventBoardAuth(this IServiceCollection services, IConfiguration config)
    {
        var publicKeyPath = config["Jwt:PublicKeyPath"];
        if (string.IsNullOrWhiteSpace(publicKeyPath))
            throw new InvalidOperationException("Jwt:PublicKeyPath is not set (env var Jwt__PublicKeyPath).");

        var internalKey = config["InternalAuth:Key"];
        if (string.IsNullOrEmpty(internalKey) || internalKey.Length < 32)
            throw new InvalidOperationException("InternalAuth:Key must be at least 32 characters (env var InternalAuth__Key).");

        // The RSA object must stay alive as long as the app runs, so it is never disposed.
        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(publicKeyPath));
        var userKey = new RsaSecurityKey(rsa);
        var serviceKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(internalKey));

        services.AddAuthentication()
            .AddJwtBearer(UserScheme, o =>
            {
                o.MapInboundClaims = false;
                o.RequireHttpsMetadata = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = UserIssuer,
                    ValidateAudience = true,
                    ValidAudience = UserAudience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = userKey,
                    ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
            })
            .AddJwtBearer(ServiceScheme, o =>
            {
                o.MapInboundClaims = false;
                o.RequireHttpsMetadata = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = InternalIssuer,
                    ValidateAudience = true,
                    ValidAudience = InternalAudience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = serviceKey,
                    ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
            });

        services.AddAuthorization(o =>
        {
            // [Authorize] without a policy name = a logged-in user token (role=user).
            o.DefaultPolicy = new AuthorizationPolicyBuilder(UserScheme)
                .RequireAuthenticatedUser()
                .RequireClaim("role", "user")
                .Build();

            // Internal endpoints: both schemes are tried, then role=service is required.
            // A user token is therefore refused with 403, and no token with 401.
            o.AddPolicy("Service", p => p
                .AddAuthenticationSchemes(UserScheme, ServiceScheme)
                .RequireAuthenticatedUser()
                .RequireClaim("role", "service"));

            o.AddPolicy("UserOrService", p => p
                .AddAuthenticationSchemes(UserScheme, ServiceScheme)
                .RequireAuthenticatedUser()
                .RequireClaim("role", "user", "service"));
        });

        return services;
    }
}
