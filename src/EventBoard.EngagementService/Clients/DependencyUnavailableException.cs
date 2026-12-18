namespace EventBoard.EngagementService.Clients;

/// <summary>Thrown by the typed clients when another service cannot be reached or answers with a 5xx error.</summary>
public class DependencyUnavailableException : Exception
{
    public DependencyUnavailableException(string service, Exception? inner = null)
        : base($"{service} is unavailable", inner)
    {
    }
}
