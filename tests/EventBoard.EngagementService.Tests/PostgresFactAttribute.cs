using Xunit;

namespace EventBoard.EngagementService.Tests;

/// <summary>A [Fact] that needs a real PostgreSQL. It is skipped when TEST_PG_CONNECTION is not set.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_PG_CONNECTION")))
            Skip = "TEST_PG_CONNECTION not set (a PostgreSQL is needed for this test)";
    }
}
