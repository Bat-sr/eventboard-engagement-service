using EventBoard.EngagementService.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventBoard.EngagementService.Tests;

/// <summary>
/// Guards against the startup crash: EF throws PendingModelChangesWarning at Database.Migrate()
/// when the model and the migrations snapshot do not match. These tests need NO database connection.
/// They fail until the migration has been created with the CI job ef:scaffold and committed.
/// </summary>
public class MigrationTests
{
    static MigrationTests()
    {
        // Same switch as Program.cs. Without it the model looks different and the test reports false changes.
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
    }

    private static EngagementDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<EngagementDbContext>()
            .UseNpgsql("Host=localhost;Database=x;Username=x;Password=x")
            .Options;
        return new EngagementDbContext(options);
    }

    [Fact]
    public void Model_has_no_pending_changes()
    {
        using var ctx = CreateContext();
        Assert.False(
            ctx.Database.HasPendingModelChanges(),
            "The EF model differs from the migrations snapshot. Run the CI job ef:scaffold (or: dotnet ef migrations add <Name>). This would crash Database.Migrate() at startup and the Kubernetes migrate Job.");
    }

    [Fact]
    public void Migrations_exist()
    {
        using var ctx = CreateContext();
        Assert.True(ctx.Database.GetMigrations().Count() >= 1);
    }
}
