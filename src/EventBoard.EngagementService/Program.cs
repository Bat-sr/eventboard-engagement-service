using System.Globalization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using EventBoard.EngagementService.Auth;
using EventBoard.EngagementService.Clients;
using EventBoard.EngagementService.Data;
using EventBoard.EngagementService.Health;
using EventBoard.EngagementService.Services;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// Controllers keep the monolith's answers (for example {success:false} with HTTP 200),
// so the automatic "400 when ModelState is invalid" filter is switched off.
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(o => o.SuppressModelStateInvalidFilter = true);

// Fail fast with a clear message if the connection string is missing.
// Set it with the env var ConnectionStrings__DefaultConnection, or with user-secrets for local runs.
var cs = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(cs))
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not set (env var ConnectionStrings__DefaultConnection or user-secrets).");

builder.Services.AddDbContext<EngagementDbContext>(options =>
    options.UseNpgsql(
    cs,
    npgsqlOptions => npgsqlOptions.EnableRetryOnFailure(
        maxRetryCount: 5,
        maxRetryDelay: TimeSpan.FromSeconds(10),
        errorCodesToAdd: null
        )
    ));

builder.Services.AddEventBoardAuth(builder.Configuration);

// Calls to other services. Every call carries a short-lived service token.
string RequireUrl(string key)
{
    var value = builder.Configuration[key];
    if (string.IsNullOrWhiteSpace(value))
        throw new InvalidOperationException($"{key} is not set (env var {key.Replace(":", "__")}).");
    return value;
}

builder.Services.AddSingleton<ServiceTokenIssuer>();
builder.Services.AddTransient<ServiceTokenHandler>();

builder.Services.AddHttpClient<UserServiceClient>(c =>
{
    c.BaseAddress = new Uri(RequireUrl("Services:UserServiceUrl"));
    c.Timeout = TimeSpan.FromSeconds(5);
}).AddHttpMessageHandler<ServiceTokenHandler>();

builder.Services.AddHttpClient<EventServiceClient>(c =>
{
    c.BaseAddress = new Uri(RequireUrl("Services:EventServiceUrl"));
    c.Timeout = TimeSpan.FromSeconds(10);
}).AddHttpMessageHandler<ServiceTokenHandler>();

builder.Services.AddHostedService<ExpiryCheckerService>();

// Liveness has no checks (the process is up). Readiness checks the database.
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" }, timeout: TimeSpan.FromSeconds(2));

var app = builder.Build();

// "--migrate-only" is used by the Kubernetes migration Job: apply migrations, then exit.
// Database:MigrateOnStartup=false is set in Kubernetes so replicas do not race to migrate.
var migrateOnly = args.Contains("--migrate-only");
var migrateOnStartup = builder.Configuration.GetValue("Database:MigrateOnStartup", true);

if (migrateOnly || migrateOnStartup)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<EngagementDbContext>();
    db.Database.Migrate();
}

if (migrateOnly)
{
    // Exit before app.Run(), so background services (ExpiryCheckerService) never start in the Job.
    app.Logger.LogInformation("Migrations applied, exiting (--migrate-only)");
    return;
}

var cultureInfo = new CultureInfo("en-US");

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(cultureInfo),
    SupportedCultures = new[] { cultureInfo },
    SupportedUICultures = new[] { cultureInfo }
});

// TLS ends at the ingress in Kubernetes and the API is only reachable inside the cluster, so there is no HTTPS redirect.

// Health and version endpoints (no [Authorize]).
app.MapHealthChecks("/healthz/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/healthz/ready", new HealthCheckOptions { Predicate = r => r.Tags.Contains("ready") });
app.MapGet("/version", (IConfiguration c, IWebHostEnvironment e) =>
    Results.Ok(new { version = c["APP_VERSION"] ?? "dev", environment = c["App:EnvironmentName"] ?? e.EnvironmentName }));

// ORDER MATTERS: Authentication must come before Authorization
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Needed so WebApplicationFactory<Program> can see the entry point in tests.
public partial class Program { }
