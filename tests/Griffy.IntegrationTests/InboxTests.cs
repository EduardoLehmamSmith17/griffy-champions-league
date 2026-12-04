using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Griffy.Application.Catalog;
using Griffy.Application.Competitions;
using Griffy.Application.Inbox;
using Griffy.Application.Teams;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Inbox;
using Griffy.Domain.Teams;
using Shouldly;

namespace Griffy.IntegrationTests;

/// <summary>
/// MVP 2, M6 (ADR-007): signed invites, the pulled queue validated a second time and the rule that nothing from the
/// public write channel reaches the championship (or the public JSONs) without the organizer's approval.
/// </summary>
public sealed class InboxTests(ApiWithDatabase api) : IClassFixture<ApiWithDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Signer_matches_the_shared_test_vector()
    {
        using var vector = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "invite-vector.example.json")));
        var root = vector.RootElement;
        var claims = root.GetProperty("claims");
        var signed = InviteSigner.Sign(
            claims.GetProperty("kid").GetString()!,
            Encoding.UTF8.GetBytes(root.GetProperty("material").GetString()!),
            claims.GetProperty("inv").GetGuid(),
            claims.GetProperty("kind").GetString()!,
            claims.GetProperty("season").GetGuid(),
            claims.GetProperty("team").GetGuid(),
            claims.GetProperty("exp").GetInt64());
        signed.ShouldBe(root.GetProperty("signed").GetString());
    }

    [Theory]
    [InlineData("displayName", "<script>alert(1)</script>")]
    [InlineData("displayName", "x'; DROP TABLE participants;--")]
    [InlineData("gamertag", "\" OR 1=1 --")]
    [InlineData("platform", "ps5")]
    [InlineData("termsVersion", "ontem")]
    public void Second_validation_refuses_markup_sql_and_bad_codes(string field, string value)
    {
        var invite = Invite.Create(InviteKind.Captain, Guid.CreateVersion7(), Guid.CreateVersion7(), 72, 20, DateTimeOffset.UtcNow);
        var payload = Registration(invite.SeasonId, invite.TeamId, "Jogador Válido");
        payload[field] = value;
        Should.Throw<DomainValidationException>(() => SubmissionPayloads.Check(SubmissionKind.PlayerRegistration, JsonSerializer.Serialize(payload), invite));
    }

    [Fact]
    public void Second_validation_refuses_unknown_fields_numeric_enums_and_wrong_scope()
    {
        var invite = Invite.Create(InviteKind.Player, Guid.CreateVersion7(), Guid.CreateVersion7(), 72, 20, DateTimeOffset.UtcNow);
        string Check(Dictionary<string, object?> p, SubmissionKind kind = SubmissionKind.PlayerRegistration) =>
            SubmissionPayloads.Check(kind, JsonSerializer.Serialize(p), invite);

        var ok = Registration(invite.SeasonId, invite.TeamId, "  Jogador   Válido ");
        JsonElement.Parse(Check(ok)).GetProperty("displayName").GetString().ShouldBe("Jogador Válido"); // trimmed and spaces collapsed

        var extra = Registration(invite.SeasonId, invite.TeamId, "Jogador Válido");
        extra["isAdmin"] = true;
        Should.Throw<DomainValidationException>(() => Check(extra));

        var numeric = Registration(invite.SeasonId, invite.TeamId, "Jogador Válido");
        numeric["position"] = 3;
        Should.Throw<DomainValidationException>(() => Check(numeric));

        Should.Throw<DomainValidationException>(() => Check(Registration(invite.SeasonId, Guid.CreateVersion7(), "Jogador Válido")));

        var crest = new Dictionary<string, object?> { ["kind"] = "TeamCrest", ["seasonId"] = invite.SeasonId, ["teamId"] = invite.TeamId };
        Should.Throw<DomainValidationException>(() => Check(crest, SubmissionKind.TeamCrest)); // a player invite never sends a crest
    }

    [Fact]
    public async Task Invites_are_signed_registered_in_the_worker_and_revocable()
    {
        var (client, season, teams) = await SetupAsync("Convites");

        var created = await api.ReadAsync<InviteCreatedDto>(await client.PostAsJsonAsync("/api/invites",
            new InviteInput(season.Id, teams[0].Id, InviteKind.Captain), ApiWithDatabase.Json, Ct));
        created.Invite.Active.ShouldBeTrue();
        created.Invite.Team.ShouldBe(teams[0].Name);
        var prefix = $"{ApiWithDatabase.SiteUrl}/convite#";
        created.Link.ShouldStartWith(prefix);
        created.Link[prefix.Length..].ShouldBe(InviteSigner.Sign("it1", ApiWithDatabase.InviteSecret, created.Invite.Id, "captain", season.Id,
            teams[0].Id, created.Invite.ExpiresAt.ToUnixTimeSeconds())); // the token travels only in the URL fragment
        api.Inbox.Registered.ShouldContain(r => r.Id == created.Invite.Id && r.Kind == "captain" && r.MaxUses == 20 && r.RevokedAt == null);

        var outsider = await api.ReadAsync<TeamDto>(await client.PostAsJsonAsync("/api/teams",
            new TeamInput("Convites Fora", "CVF", "#C9A45C", null, teams[0].PlatformId, false), ApiWithDatabase.Json, Ct));
        (await client.PostAsJsonAsync("/api/invites", new InviteInput(season.Id, outsider.Id, InviteKind.Player), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // team not registered in the championship
        (await client.PostAsJsonAsync("/api/invites", new InviteInput(season.Id, teams[0].Id, InviteKind.Player, MaxUses: 500), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var revoked = await api.ReadAsync<InviteDto>(await client.PostAsync($"/api/invites/{created.Invite.Id}/revoke", null, Ct));
        revoked.Active.ShouldBeFalse();
        api.Inbox.Registered.ShouldContain(r => r.Id == created.Invite.Id && r.RevokedAt != null);
        (await api.ReadAsync<List<InviteDto>>(await client.GetAsync($"/api/invites?seasonId={season.Id}", Ct))).ShouldHaveSingleItem().Active.ShouldBeFalse();
        (await client.GetAsync($"/api/invites?seasonId={season.Id}", Ct)).Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
    }

    [Fact]
    public async Task Pulled_submissions_are_validated_again_and_nothing_changes_until_approved()
    {
        var (client, season, teams) = await SetupAsync("Fila");
        var captain = await CreateInviteAsync(client, season.Id, teams[0].Id, InviteKind.Captain);
        var player = await CreateInviteAsync(client, season.Id, teams[1].Id, InviteKind.Player);
        var revoked = await CreateInviteAsync(client, season.Id, teams[1].Id, InviteKind.Player);
        await api.ReadAsync<InviteDto>(await client.PostAsync($"/api/invites/{revoked}/revoke", null, Ct));

        var later = DateTimeOffset.UtcNow.AddMinutes(1).ToUnixTimeMilliseconds();
        var accepted = Submit(captain, Registration(season.Id, teams[0].Id, "Fila Convidado Um"));
        var rejected = Submit(player, Registration(season.Id, teams[1].Id, "Fila Convidado Dois"));
        var crestId = Submit(captain, Crest(season.Id, teams[0].Id), CatalogAndParticipantsTests.Png());
        Submit(captain, Registration(season.Id, teams[1].Id, "Fila Fora Do Escopo")); // other team
        Submit(player, Registration(season.Id, teams[1].Id, "<img src=x onerror=alert(1)>"));
        Submit(player, Registration(season.Id, teams[1].Id, "Robert'); DROP TABLE participants;--"));
        Submit(player, Crest(season.Id, teams[1].Id), CatalogAndParticipantsTests.Png()); // player invite cannot send crests
        Submit(captain, Crest(season.Id, teams[0].Id), Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"));
        Submit(captain, Crest(season.Id, teams[0].Id), [.. Encoding.ASCII.GetBytes("\x89PNG\r\n\x1a\n"), .. Encoding.UTF8.GetBytes("<script>alert(1)</script>")]);
        Submit(revoked, Registration(season.Id, teams[1].Id, "Fila Depois Da Revogação"), createdAt: later);
        Submit(Guid.CreateVersion7(), Registration(season.Id, teams[1].Id, "Fila Convite Desconhecido"));
        var before = await PublishedTextAsync();
        var mine = api.Inbox.Queue.Select(q => q.Id).ToHashSet(); // the class shares one database with other tests

        var pull = await api.ReadAsync<PullResultDto>(await client.PostAsync("/api/inbox/pull", null, Ct));
        pull.ShouldBe(new PullResultDto(3, 8, 0));
        api.Inbox.Acked.ShouldContain(accepted);
        api.Inbox.Queue.ShouldBeEmpty();

        // Pending and refused items are private: no participant, no squad entry, no published change.
        (await PublishedTextAsync()).ShouldBe(before);
        (await client.GetStringAsync("/api/participants", Ct)).ShouldNotContain("Fila Convidado");
        var pending = (await api.ReadAsync<List<InboxItemDto>>(await client.GetAsync("/api/inbox?status=Pending", Ct))).Where(i => mine.Contains(i.Id));
        pending.Select(i => i.Id).ShouldBe([accepted, rejected, crestId], ignoreOrder: true);
        var refused = (await api.ReadAsync<List<InboxItemDto>>(await client.GetAsync("/api/inbox?status=Rejected", Ct))).Where(i => mine.Contains(i.Id)).ToList();
        refused.Count.ShouldBe(8);
        refused.ShouldAllBe(i => i.Reason!.StartsWith("Recusado na revalidação", StringComparison.Ordinal) && !i.HasImage);
        refused.ShouldAllBe(i => i.Payload.ValueKind == JsonValueKind.Object && !i.Payload.EnumerateObject().Any());

        // A redelivered item (ack lost) is not stored twice.
        Submit(captain, Registration(season.Id, teams[0].Id, "Fila Convidado Um"), id: accepted);
        (await api.ReadAsync<PullResultDto>(await client.PostAsync("/api/inbox/pull", null, Ct))).ShouldBe(new PullResultDto(0, 0, 1));

        // The private crest image is served re-encoded to the organizer only.
        var image = await client.GetAsync($"/api/inbox/{crestId}/image", Ct);
        image.StatusCode.ShouldBe(HttpStatusCode.OK);
        image.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");
        (await client.GetAsync($"/api/inbox/{refused[0].Id}/image", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Approval applies it to the official database and publishes.
        var approved = await api.ReadAsync<InboxItemDto>(await client.PostAsync($"/api/inbox/{accepted}/approve", null, Ct));
        approved.Status.ShouldBe(InboxStatus.Approved);
        var roster = await api.ReadAsync<List<RosterEntryDto>>(await client.GetAsync($"/api/seasons/{season.Id}/roster", Ct));
        roster.ShouldHaveSingleItem().TeamId.ShouldBe(teams[0].Id);
        // The link counts as Pro Clubs: the player also joins the team's permanent squad in the register.
        var members = await api.ReadAsync<List<TeamMemberDto>>(await client.GetAsync("/api/team-members", Ct));
        members.ShouldContain(m => m.ParticipantId == roster[0].ParticipantId && m.TeamId == teams[0].Id);
        (await PublishedTextAsync()).ShouldContain("Fila Convidado Um");
        (await client.PostAsync($"/api/inbox/{accepted}/approve", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsync($"/api/inbox/{refused[0].Id}/approve", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        await api.ReadAsync<InboxItemDto>(await client.PostAsync($"/api/inbox/{crestId}/approve", null, Ct));
        (await api.ReadAsync<List<TeamDto>>(await client.GetAsync("/api/teams", Ct))).Single(t => t.Id == teams[0].Id).CrestPath.ShouldNotBeNull();

        (await client.PostAsJsonAsync($"/api/inbox/{rejected}/reject", new RejectInput("x"), ApiWithDatabase.Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var no = await api.ReadAsync<InboxItemDto>(await client.PostAsJsonAsync($"/api/inbox/{rejected}/reject", new RejectInput("Nome não confere."), ApiWithDatabase.Json, Ct));
        no.Status.ShouldBe(InboxStatus.Rejected);
        (await PublishedTextAsync()).ShouldNotContain("Fila Convidado Dois");
    }

    [Fact]
    public async Task Captain_players_link_squad_status_team_data_and_revocation_cascade()
    {
        var (client, season, teams) = await SetupAsync("Capitão");
        var captainCreated = await api.ReadAsync<InviteCreatedDto>(await client.PostAsJsonAsync("/api/invites",
            new InviteInput(season.Id, teams[0].Id, InviteKind.Captain), ApiWithDatabase.Json, Ct));
        var captain = captainCreated.Invite.Id;
        (await client.PostAsJsonAsync("/api/invites", new InviteInput(season.Id, teams[0].Id, InviteKind.Competitor), ApiWithDatabase.Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // Clubs uses the captain link for check-in and result

        // The Worker created a players link for the captain; the local API learns it on the pull, before the
        // registrations sent through it.
        var players = Guid.CreateVersion7();
        Submit(captain, new Dictionary<string, object?>
        {
            ["kind"] = "PlayerInvite",
            ["seasonId"] = season.Id,
            ["teamId"] = teams[0].Id,
            ["inviteId"] = players,
            ["expiresAt"] = captainCreated.Invite.ExpiresAt.ToUnixTimeMilliseconds(),
            ["maxUses"] = 10,
        }, createdAt: DateTimeOffset.UtcNow.AddSeconds(-10).ToUnixTimeMilliseconds());
        var first = Submit(players, Registration(season.Id, teams[0].Id, "Capitão Jogador Um"));
        var copy = Submit(players, Registration(season.Id, teams[0].Id, "Capitão Jogador Um")); // same gamertag twice
        var profile = Submit(captain, new Dictionary<string, object?>
        {
            ["kind"] = "TeamProfile",
            ["seasonId"] = season.Id,
            ["teamId"] = teams[0].Id,
            ["name"] = "Capitão Renomeado",
            ["shortName"] = "CRN",
            ["primaryColor"] = "#112233",
            ["secondaryColor"] = null,
        });
        (await api.ReadAsync<PullResultDto>(await client.PostAsync("/api/inbox/pull", null, Ct))).ShouldBe(new PullResultDto(3, 0, 0, 1));

        var invites = await api.ReadAsync<List<InviteDto>>(await client.GetAsync($"/api/invites?seasonId={season.Id}", Ct));
        var derived = invites.Single(i => i.Id == players);
        derived.FromCaptain.ShouldBeTrue();
        derived.Kind.ShouldBe(InviteKind.Player);
        derived.Received.ShouldBe(2);

        // Duplicates are flagged for the organizer, never decided by the machine.
        var pending = await api.ReadAsync<List<InboxItemDto>>(await client.GetAsync("/api/inbox?status=Pending", Ct));
        pending.Single(i => i.Id == copy).Warnings.ShouldNotBeNull().ShouldNotBeEmpty();

        await api.ReadAsync<InboxItemDto>(await client.PostAsync($"/api/inbox/{first}/approve", null, Ct));
        (await client.PostAsync($"/api/inbox/{copy}/approve", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // already in a squad
        await api.ReadAsync<InboxItemDto>(await client.PostAsJsonAsync($"/api/inbox/{copy}/reject", new RejectInput("Inscrição repetida."), ApiWithDatabase.Json, Ct));
        await api.ReadAsync<InboxItemDto>(await client.PostAsync($"/api/inbox/{profile}/approve", null, Ct));
        (await api.ReadAsync<List<TeamDto>>(await client.GetAsync("/api/teams", Ct))).Single(t => t.Id == teams[0].Id).Name.ShouldBe("Capitão Renomeado");
        (await PublishedTextAsync()).ShouldContain("Capitão Jogador Um"); // eligible on the public site

        // Captain and players see the squad status through the Worker receipts.
        api.Inbox.Reported.ShouldContain(r => r.Id == first && r.Status == "approved");
        api.Inbox.Reported.ShouldContain(r => r.Id == copy && r.Status == "rejected" && r.Reason == "Inscrição repetida.");

        // Revoking the captain link revokes the players link too, here and in the Worker.
        await api.ReadAsync<InviteDto>(await client.PostAsync($"/api/invites/{captain}/revoke", null, Ct));
        api.Inbox.Registered.ShouldContain(r => r.Id == players && r.RevokedAt != null);
        Submit(players, Registration(season.Id, teams[0].Id, "Capitão Depois Da Revogação"), createdAt: DateTimeOffset.UtcNow.AddMinutes(1).ToUnixTimeMilliseconds());
        (await api.ReadAsync<PullResultDto>(await client.PostAsync("/api/inbox/pull", null, Ct))).ShouldBe(new PullResultDto(0, 1, 0, 0));
    }

    [Fact]
    public async Task A_link_registration_follows_the_participation_rules()
    {
        // E9: the link path calls the same guard as the admin screens. Same gamertag = same person (R6), so a second
        // Pro Clubs championship at the same time is refused (R1) and nothing is saved.
        var (client, first, firstTeams) = await SetupAsync("Link Um");
        var (_, second, secondTeams) = await SetupAsync("Link Dois");
        var one = await CreateInviteAsync(client, first.Id, firstTeams[0].Id, InviteKind.Player);
        var two = await CreateInviteAsync(client, second.Id, secondTeams[0].Id, InviteKind.Player);
        var joined = Submit(one, Registration(first.Id, firstTeams[0].Id, "Link Jogador R1"));
        var again = Submit(two, Registration(second.Id, secondTeams[0].Id, "Link Jogador R1"));
        (await api.ReadAsync<PullResultDto>(await client.PostAsync("/api/inbox/pull", null, Ct))).Received.ShouldBe(2);

        await api.ReadAsync<InboxItemDto>(await client.PostAsync($"/api/inbox/{joined}/approve", null, Ct));
        var refused = await client.PostAsync($"/api/inbox/{again}/approve", null, Ct);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var message = await refused.Content.ReadAsStringAsync(Ct);
        message.ShouldContain("R1");
        message.ShouldContain("Liga Link Um");
        var roster = await api.ReadAsync<List<RosterEntryDto>>(await client.GetAsync($"/api/seasons/{second.Id}/roster", Ct));
        roster.ShouldBeEmpty();
    }

    private static Dictionary<string, object?> Registration(Guid season, Guid team, string name) => new()
    {
        ["kind"] = "PlayerRegistration",
        ["seasonId"] = season,
        ["teamId"] = team,
        ["displayName"] = name,
        ["identityKind"] = "Psn",
        ["gamertag"] = name.Replace(' ', '_'),
        ["platform"] = "PS5",
        ["position"] = "Forward",
        ["acceptedTerms"] = true,
        ["termsVersion"] = "2026-12-01",
    };

    private static Dictionary<string, object?> Crest(Guid season, Guid team) => new()
    {
        ["kind"] = "TeamCrest",
        ["seasonId"] = season,
        ["teamId"] = team,
    };

    private Guid Submit(Guid invite, Dictionary<string, object?> payload, byte[]? image = null, long? createdAt = null, Guid? id = null)
    {
        var submission = new RemoteSubmission(id ?? Guid.CreateVersion7(), invite, (string)payload["kind"]!, JsonSerializer.Serialize(payload),
            image is not null, createdAt ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        api.Inbox.Queue.Add(submission);
        if (image is not null)
        {
            api.Inbox.Images[submission.Id] = image;
        }

        return submission.Id;
    }

    private async Task<Guid> CreateInviteAsync(HttpClient client, Guid season, Guid team, InviteKind kind) =>
        (await api.ReadAsync<InviteCreatedDto>(await client.PostAsJsonAsync("/api/invites", new InviteInput(season, team, kind), ApiWithDatabase.Json, Ct))).Invite.Id;

    private async Task<string> PublishedTextAsync()
    {
        var text = new StringBuilder();
        foreach (var file in Directory.EnumerateFiles(api.PublishRoot, "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var content = await File.ReadAllTextAsync(file, Ct);
            if (!file.EndsWith("manifest.json", StringComparison.Ordinal))
            {
                text.Append(file).Append(content);
            }
        }

        return text.ToString();
    }

    private async Task<(HttpClient Client, SeasonDto Season, List<TeamDto> Teams)> SetupAsync(string tag)
    {
        var client = api.Client();
        var platforms = await api.ReadAsync<List<PlatformDto>>(await client.GetAsync("/api/platforms", Ct));
        var ps5 = platforms.Single(p => p.Code == "PS5").Id;
        var versions = await api.ReadAsync<List<GameVersionDto>>(await client.GetAsync("/api/game-versions", Ct));
        var fc27 = versions.Single(v => v.ShortName == "FC 27").Id;

        var teams = new List<TeamDto>();
        for (var i = 1; i <= 2; i++)
        {
            teams.Add(await api.ReadAsync<TeamDto>(await client.PostAsJsonAsync("/api/teams",
                new TeamInput($"{tag} Time {i}", $"{tag[0]}T{i}", "#C9A45C", null, ps5, false), ApiWithDatabase.Json, Ct)));
        }

        var season = await api.ReadAsync<SeasonDto>(await client.PostAsJsonAsync("/api/seasons",
            new SeasonInput($"Liga {tag}", "1", fc27, null, null, null, false, null, null, Modality: Modality.Clubs, ClubsRules: new ClubsRules()), ApiWithDatabase.Json, Ct));
        (await client.PutAsJsonAsync($"/api/seasons/{season.Id}/divisions/{season.Divisions.Single().Id}/registrations",
            teams.Select(t => new RegistrationDto(t.Id, ps5, null)).ToList(), ApiWithDatabase.Json, Ct)).EnsureSuccessStatusCode();
        return (client, season, teams);
    }
}
