using System.Text.Json.Serialization;
using Griffy.Api;
using Griffy.Api.Endpoints;
using Griffy.Api.Errors;
using Griffy.Api.Security;
using Griffy.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// The API always runs on the organizer's machine. Production (Neon + R2) secrets live in a separate
// user-secrets store so they never mix with the local Docker development secrets.
if (builder.Environment.IsProduction())
{
    builder.Configuration.AddUserSecrets(ProductionSecrets.UserSecretsId);
}

var localApi = builder.AddLocalSecurity();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddGriffyInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);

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
app.MapSeasonEndpoints();

app.Run();

public partial class Program;
