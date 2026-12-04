using System.Text.Json.Serialization;
using Griffy.Api;
using Griffy.Api.Endpoints;
using Griffy.Api.Errors;
using Griffy.Api.Security;
using Griffy.Infrastructure;
using Griffy.Infrastructure.Logging;

var builder = WebApplication.CreateBuilder(args);

// The API always runs on the organizer's machine. Production (Neon + R2) secrets live in a separate
// user-secrets store so they never mix with the local Docker development secrets.
if (builder.Environment.IsProduction())
{
    builder.Configuration.AddUserSecrets(ProductionSecrets.UserSecretsId);
}
else if (builder.Environment.IsEnvironment(ReleaseChannel.StagingEnvironment))
{
    // MVP 2 staging (Neon branch mvp2, R2 staging bucket): its own secrets store, never the production one.
    builder.Configuration.AddUserSecrets(ReleaseChannel.StagingSecretsId);
}

// Preview code (branch mvp2) refuses production before anything connects to the database or to the storage.
ReleaseChannel.EnsureAllowed(builder.Configuration, builder.Environment);

var localApi = builder.AddLocalSecurity();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    // Every problem response carries a stable code and a reference the user can report (see ErrorCatalog).
    var extensions = context.ProblemDetails.Extensions;
    extensions.TryAdd("reference", ErrorReference.For(context.HttpContext));
    extensions.TryAdd("code", context.ProblemDetails.Status switch
    {
        StatusCodes.Status404NotFound => ErrorCatalog.NotFound,
        StatusCodes.Status401Unauthorized => ErrorCatalog.Unauthorized,
        >= 500 => ErrorCatalog.Unexpected,
        _ => ErrorCatalog.BadRequest,
    });
    if (context.ProblemDetails.Status == StatusCodes.Status404NotFound && context.ProblemDetails.Title == "Not Found")
    {
        context.ProblemDetails.Title = "Recurso não encontrado.";
        context.ProblemDetails.Detail = ErrorCatalog.NotFoundDetail;
    }
});

// Detailed audit log (JSON lines) in the local data folder; never versioned (.gitignore: .data/).
if (!builder.Environment.IsEnvironment("Testing"))
{
    var logDirectory = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Logging:FileDirectory"] ?? "../../.data/logs");
    builder.Logging.AddProvider(new JsonFileLoggerProvider(logDirectory));
}
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddGriffyInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddHostedService<Griffy.Api.PublicationWorker>();
builder.Services.AddHostedService<Griffy.Api.RetentionWorker>();

var app = builder.Build();

// Local Docker database only: apply migrations on startup. Neon migrations run with a separate
// privileged user and are never applied by the application user (see docs/setup-local.md).
if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.Services.MigrateDatabaseAsync();
}

// Errors never expose internal details (ProblemDetails without exception data).
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseLocalSecurity(localApi);
app.MapSystemEndpoints();
app.MapCatalogEndpoints();
app.MapParticipantEndpoints();
app.MapTeamEndpoints();
app.MapInboxEndpoints();
app.MapSeasonEndpoints();
app.MapEventEndpoints();
app.MapDrawEndpoints();
app.MapMatchEndpoints();
app.MapDashboardEndpoints();
app.MapHonoursEndpoints();
app.MapArtEndpoints();
app.MapAdminEndpoints();

app.Run();

public partial class Program;
