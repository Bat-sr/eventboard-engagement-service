using System.Security.Claims;

namespace EventBoard.EngagementService.Auth;

/// <summary>Reads the user id and the user name from the JWT claims "sub" and "name" (no claim mapping).</summary>
public static class ClaimsPrincipalExtensions
{
    public static string? GetUserId(this ClaimsPrincipal user) => user.FindFirst("sub")?.Value;

    /// <summary>The Identity UserName, which is the e-mail address (same value the monolith put in ClaimTypes.Name).</summary>
    public static string? GetUserName(this ClaimsPrincipal user) => user.FindFirst("name")?.Value;
}
