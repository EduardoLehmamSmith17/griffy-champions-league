using Griffy.Application.Competitions;
using Griffy.Application.Teams;

namespace Griffy.Api.Endpoints;

public static class SeasonEndpoints
{
    public sealed record TemplateNameInput(string Name);

    public static void MapSeasonEndpoints(this IEndpointRouteBuilder app)
    {
        var seasons = app.MapGroup("/api/seasons");

        seasons.MapGet("/", (SeasonService s, CancellationToken ct) => s.ListAsync(ct));
        seasons.MapGet("/{id:guid}", (Guid id, SeasonService s, CancellationToken ct) => s.GetAsync(id, ct));
        seasons.MapGet("/{id:guid}/preview", (Guid id, SeasonService s, CancellationToken ct) => s.PreviewAsync(id, ct));
        seasons.MapPost("/", async (SeasonInput input, SeasonService s, CancellationToken ct) =>
            Results.Json(await s.CreateAsync(input, ct), statusCode: StatusCodes.Status201Created));
        seasons.MapPut("/{id:guid}", async (Guid id, SeasonInput input, SeasonService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.UpdateAsync(id, input, ct)));
        seasons.MapPut("/{id:guid}/divisions/{divisionId:guid}/registrations",
            async (Guid id, Guid divisionId, List<RegistrationDto> registrations, SeasonService s, TeamService teams, HttpContext http, CancellationToken ct) =>
            {
                var saved = await s.SetRegistrationsAsync(id, divisionId, registrations, ct);
                await teams.SeedRostersAsync(id, ct); // Clubs: registered teams bring their permanent squads
                return await Publication.AfterChangeAsync(http, saved);
            });
        seasons.MapPut("/{id:guid}/divisions/{divisionId:guid}/platform-merges",
            async (Guid id, Guid divisionId, List<PlatformMergeDto> merges, SeasonService s, HttpContext http, CancellationToken ct) =>
                await Publication.AfterChangeAsync(http, await s.SetPlatformMergesAsync(id, divisionId, merges, ct)));

        // Lifecycle (each change publishes: registration opens publicly; freezing publishes the rules version).
        seasons.MapPost("/{id:guid}/open-registration", async (Guid id, SeasonService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.OpenRegistrationAsync(id, ct)));
        seasons.MapPost("/{id:guid}/back-to-draft", async (Guid id, SeasonService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.BackToDraftAsync(id, ct)));
        // Soft delete: never-started championships are archived, never erased.
        seasons.MapPost("/{id:guid}/archive", async (Guid id, SeasonService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ArchiveAsync(id, true, ct)));
        seasons.MapPost("/{id:guid}/restore", async (Guid id, SeasonService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ArchiveAsync(id, false, ct)));
        seasons.MapPost("/{id:guid}/freeze", async (Guid id, SeasonService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.CloseAndFreezeAsync(id, ct)));

        // Templates and cloning (never copy results, statistics or validations).
        seasons.MapPost("/{id:guid}/clone", async (Guid id, CloneInput input, SeasonService s, CancellationToken ct) =>
            Results.Json(await s.CloneAsync(id, input, ct), statusCode: StatusCodes.Status201Created));
        seasons.MapPost("/{id:guid}/save-as-template", async (Guid id, TemplateNameInput input, SeasonService s, CancellationToken ct) =>
            Results.Json(await s.SaveAsTemplateAsync(id, input.Name, ct), statusCode: StatusCodes.Status201Created));

        var templates = app.MapGroup("/api/competition-templates");
        templates.MapGet("/", (SeasonService s, CancellationToken ct) => s.ListTemplatesAsync(ct));
        templates.MapPost("/{id:guid}/archive", (Guid id, SeasonService s, CancellationToken ct) => s.ArchiveTemplateAsync(id, true, ct));
        templates.MapPost("/{id:guid}/restore", (Guid id, SeasonService s, CancellationToken ct) => s.ArchiveTemplateAsync(id, false, ct));
        templates.MapPost("/create-season", async (FromTemplateInput input, SeasonService s, CancellationToken ct) =>
            Results.Json(await s.CreateFromTemplateAsync(input, ct), statusCode: StatusCodes.Status201Created));
    }
}
