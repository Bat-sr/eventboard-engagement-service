using EventBoard.EngagementService.Clients;

namespace EventBoard.EngagementService.Services;

/// <summary>
/// The old ExpiryCheckerService. Every 30 seconds it asks event-service to mark due posts as "Expired".
/// event-service owns the posts and runs the same query as before. The call is safe to repeat,
/// so running two copies of this service does no harm.
/// </summary>
public class ExpiryCheckerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<ExpiryCheckerService> _logger;

    public ExpiryCheckerService(IServiceScopeFactory scopeFactory, IConfiguration config, ILogger<ExpiryCheckerService> logger)
    {
        _scopeFactory = scopeFactory;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_config.GetValue("Expiry:Enabled", true))
        {
            _logger.LogInformation("ExpiryChecker is disabled (Expiry:Enabled=false)");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            await CheckExpiredPosts(stoppingToken);

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task CheckExpiredPosts(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var events = scope.ServiceProvider.GetRequiredService<EventServiceClient>();

            var count = await events.ExpireDuePostsAsync(cancellationToken);
            _logger.LogInformation("ExpiryChecker: found {Count} expired posts", count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // shutting down
        }
        catch (Exception ex)
        {
            // event-service may be starting or down. The next round (30 seconds later) tries again.
            _logger.LogWarning(ex, "ExpiryChecker: could not reach event-service, will retry");
        }
    }
}
