using Griffy.Application.Inbox;
using Griffy.Domain.Inbox;

namespace Griffy.Api.Endpoints;

/// <summary>
/// ADR-007 public write, organizer side (local token required like every admin endpoint): invites, pulling the
/// inbox Worker queue and approving or refusing what came in. Only an approval changes the championship.
/// </summary>
public static class InboxEndpoints
{
    public static void MapInboxEndpoints(this IEndpointRouteBuilder app)
    {
        var invites = app.MapGroup("/api/invites");
        invites.MapGet("/", (Guid seasonId, InboxService s, CancellationToken ct) => s.InvitesAsync(seasonId, ct));
        invites.MapPost("/", async (InviteInput input, InboxService s, CancellationToken ct) =>
            Results.Json(await s.CreateInviteAsync(input, ct), statusCode: StatusCodes.Status201Created));
        invites.MapPost("/{id:guid}/revoke", (Guid id, InboxService s, CancellationToken ct) => s.RevokeInviteAsync(id, ct));

        var inbox = app.MapGroup("/api/inbox");
        inbox.MapGet("/", (InboxStatus? status, InboxService s, CancellationToken ct) => s.ListAsync(status, ct));
        inbox.MapPost("/pull", async (InboxService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.PullAsync(ct))); // check-ins and agreeing results apply at once
        inbox.MapGet("/{id:guid}/image", async (Guid id, InboxService s, CancellationToken ct) =>
            Results.File(await s.ImageAsync(id, ct), "image/webp"));
        inbox.MapPost("/{id:guid}/reject", (Guid id, RejectInput input, InboxService s, CancellationToken ct) => s.RejectAsync(id, input, ct));
        inbox.MapPost("/{id:guid}/approve", async (Guid id, InboxService s, HttpContext http, CancellationToken ct) =>
            await Publication.AfterChangeAsync(http, await s.ApproveAsync(id, ct)));
    }
}
