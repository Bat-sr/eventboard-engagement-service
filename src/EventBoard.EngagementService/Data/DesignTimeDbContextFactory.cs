using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EventBoard.EngagementService.Data;

/// <summary>
/// Used only by "dotnet ef migrations add" (the CI job ef:scaffold). It never connects to a database.
/// The legacy timestamp switch MUST be set here too. Without it EF would generate "timestamp with time zone"
/// columns, and Database.Migrate() would then report PendingModelChangesWarning at startup.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<EngagementDbContext>
{
    public EngagementDbContext CreateDbContext(string[] args)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

        var options = new DbContextOptionsBuilder<EngagementDbContext>()
            .UseNpgsql("Host=localhost;Database=design_time_only;Username=design;Password=design")
            .Options;

        return new EngagementDbContext(options);
    }
}
