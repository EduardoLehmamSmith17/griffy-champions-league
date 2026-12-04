using Griffy.Domain.Common;
using Griffy.Domain.Inbox;
using Shouldly;

namespace Griffy.Domain.Tests.Inbox;

/// <summary>M6 (ADR-007): invite limits and the approval lifecycle of a pulled submission.</summary>
public sealed class InviteTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 20)]
    [InlineData(24 * 31, 20)]
    [InlineData(72, 0)]
    [InlineData(72, 101)]
    public void Invite_validity_and_uses_are_bounded(int hours, int uses) =>
        Should.Throw<DomainValidationException>(() => Invite.Create(InviteKind.Player, Guid.CreateVersion7(), Guid.CreateVersion7(), hours, uses, Now));

    [Fact]
    public void Player_invite_only_registers_and_revocation_is_final()
    {
        var invite = Invite.Create(InviteKind.Player, Guid.CreateVersion7(), Guid.CreateVersion7(), 72, 20, Now);
        invite.Allows(SubmissionKind.PlayerRegistration).ShouldBeTrue();
        invite.Allows(SubmissionKind.TeamCrest).ShouldBeFalse();
        invite.IsActive(Now).ShouldBeTrue();
        invite.IsActive(Now.AddHours(72)).ShouldBeFalse();

        invite.Revoke(Now.AddMinutes(1));
        invite.IsActive(Now.AddMinutes(2)).ShouldBeFalse();
        Should.Throw<DomainValidationException>(() => invite.Revoke(Now.AddMinutes(3)));
    }

    [Fact]
    public void Submission_is_decided_once_and_rejection_needs_a_reason()
    {
        var item = InboxItem.Received(Guid.CreateVersion7(), Guid.CreateVersion7(), SubmissionKind.TeamCrest, "{}", [1, 2, 3], Now, Now);
        item.Status.ShouldBe(InboxStatus.Pending);
        Should.Throw<DomainValidationException>(() => item.Reject("x", Now));

        item.Reject("Escudo com marca de terceiro.", Now);
        item.Status.ShouldBe(InboxStatus.Rejected);
        item.Image.ShouldBeNull(); // the private image is dropped once decided
        Should.Throw<DomainValidationException>(() => item.Approve(Now));
    }

    [Fact]
    public void Players_link_derives_from_an_active_captain_and_never_outlives_it()
    {
        var captain = Invite.Create(InviteKind.Captain, Guid.CreateVersion7(), Guid.CreateVersion7(), 72, 20, Now);
        var players = Invite.Derived(Guid.CreateVersion7(), captain, captain.ExpiresAt, 10, Now);
        players.Kind.ShouldBe(InviteKind.Player);
        players.ParentId.ShouldBe(captain.Id);
        (players.SeasonId, players.TeamId).ShouldBe((captain.SeasonId, captain.TeamId));
        players.Allows(SubmissionKind.PlayerRegistration).ShouldBeTrue();
        players.Allows(SubmissionKind.MatchResult).ShouldBeFalse();

        Should.Throw<DomainValidationException>(() => Invite.Derived(Guid.CreateVersion7(), captain, captain.ExpiresAt.AddHours(1), 10, Now));
        Should.Throw<DomainValidationException>(() => Invite.Derived(Guid.CreateVersion7(), players, captain.ExpiresAt, 10, Now));
        captain.Revoke(Now);
        Should.Throw<DomainValidationException>(() => Invite.Derived(Guid.CreateVersion7(), captain, captain.ExpiresAt, 10, Now.AddMinutes(1)));
    }

    [Fact]
    public void Competitor_link_only_checks_in_and_sends_results()
    {
        var competitor = Invite.Create(InviteKind.Competitor, Guid.CreateVersion7(), Guid.CreateVersion7(), 72, 20, Now);
        competitor.Allows(SubmissionKind.CheckIn).ShouldBeTrue();
        competitor.Allows(SubmissionKind.MatchResult).ShouldBeTrue();
        competitor.Allows(SubmissionKind.PlayerRegistration).ShouldBeFalse();
        competitor.Allows(SubmissionKind.PlayerInvite).ShouldBeFalse();
    }
}
