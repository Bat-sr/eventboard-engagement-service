using System.Net;
using EventBoard.EngagementService.Clients;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EventBoard.EngagementService.Tests;

/// <summary>
/// Starts the real app in memory. Settings are process environment variables because minimal hosting reads
/// configuration early, so UseSetting would be applied too late.
/// user-service and event-service are replaced by fake handlers, so no other service is needed.
/// With TEST_PG_CONNECTION set, every factory gets its own fresh database and migrates it at startup.
/// </summary>
public class TestAppFactory : WebApplicationFactory<Program>
{
    /// <summary>The activity date that the fake event-service reports for every post. The default is in the past.</summary>
    public DateTime PostActivityDate { get; set; } = DateTime.Now.AddDays(-1);

    /// <summary>Set to false to make the fake event-service answer 404 ("Post not found").</summary>
    public bool PostExists { get; set; } = true;

    public StubHandler UserStub { get; }
    public StubHandler EventStub { get; }

    public TestAppFactory()
    {
        UserStub = new StubHandler(request =>
        {
            var id = request.RequestUri!.Segments.Last().TrimEnd('/');
            return StubHandler.Json(HttpStatusCode.OK, new { id, userName = id + "@example.com", displayName = "User " + id, profileSlug = id });
        });

        EventStub = new StubHandler(request =>
        {
            if (request.Method == HttpMethod.Post)
                return StubHandler.Json(HttpStatusCode.OK, new { expired = 0 });

            if (!PostExists)
                return StubHandler.Empty(HttpStatusCode.NotFound);

            var id = int.Parse(request.RequestUri!.Segments.Last().TrimEnd('/'));
            return StubHandler.Json(HttpStatusCode.OK, new { id, title = "Fake post", activityDate = PostActivityDate, ownerId = "someone" });
        });

        var pg = Environment.GetEnvironmentVariable("TEST_PG_CONNECTION");
        if (!string.IsNullOrWhiteSpace(pg))
        {
            var builder = new NpgsqlConnectionStringBuilder(pg)
            {
                Database = "t_engagement_" + Guid.NewGuid().ToString("N")
            };
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", builder.ConnectionString);
            Environment.SetEnvironmentVariable("Database__MigrateOnStartup", "true");
        }
        else
        {
            // Port 1 is closed, so the readiness check fails fast.
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection",
                "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=1");
            Environment.SetEnvironmentVariable("Database__MigrateOnStartup", "false");
        }

        Environment.SetEnvironmentVariable("Jwt__PublicKeyPath", TestKeys.PublicPath);
        Environment.SetEnvironmentVariable("InternalAuth__Key", TestKeys.InternalKey);
        Environment.SetEnvironmentVariable("InternalAuth__ServiceName", "engagement-service");
        Environment.SetEnvironmentVariable("Services__UserServiceUrl", "http://user-service.test");
        Environment.SetEnvironmentVariable("Services__EventServiceUrl", "http://event-service.test");
        // The 30-second expiry loop is off in tests.
        Environment.SetEnvironmentVariable("Expiry__Enabled", "false");
        Environment.SetEnvironmentVariable("APP_VERSION", "test");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient<UserServiceClient>().ConfigurePrimaryHttpMessageHandler(() => UserStub);
            services.AddHttpClient<EventServiceClient>().ConfigurePrimaryHttpMessageHandler(() => EventStub);
        });
    }
}
