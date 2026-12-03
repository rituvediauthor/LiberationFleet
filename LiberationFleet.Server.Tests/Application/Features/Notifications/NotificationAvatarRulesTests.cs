using FluentAssertions;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Application.Features.Notifications.Contracts;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Tests.Application.Features.Notifications;

public class NotificationAvatarRulesTests
{
    [Theory]
    [InlineData(NotificationKind.NewSeason)]
    [InlineData(NotificationKind.NewCycle)]
    [InlineData(NotificationKind.SurvivalThresholdsRefreshed)]
    public void System_kinds_have_no_avatar_subject(NotificationKind kind)
    {
        var subject = NotificationAvatarRules.ResolveAvatarSubjectUserId(new NotificationDto
        {
            Kind = kind,
            ActorUserId = 9,
            RelatedEntityId = 9
        });

        subject.Should().BeNull();
        NotificationAvatarRules.IsSystemKind(kind).Should().BeTrue();
    }

    [Theory]
    [InlineData(NotificationKind.NewCrewmate)]
    [InlineData(NotificationKind.CrewmateKicked)]
    [InlineData(NotificationKind.CrewmateRejoinAllowed)]
    public void Membership_kinds_use_related_entity_as_subject(NotificationKind kind)
    {
        var subject = NotificationAvatarRules.ResolveAvatarSubjectUserId(new NotificationDto
        {
            Kind = kind,
            ActorUserId = 3,
            RelatedEntityId = 42
        });

        subject.Should().Be(42);
    }

    [Fact]
    public void Actor_driven_kinds_use_actor_user_id()
    {
        var subject = NotificationAvatarRules.ResolveAvatarSubjectUserId(new NotificationDto
        {
            Kind = NotificationKind.NewGiftComment,
            ActorUserId = 17,
            RelatedEntityId = 99
        });

        subject.Should().Be(17);
    }

    [Fact]
    public void Anonymous_proposal_kinds_have_no_avatar_subject()
    {
        var subject = NotificationAvatarRules.ResolveAvatarSubjectUserId(new NotificationDto
        {
            Kind = NotificationKind.NewProposal,
            ActorUserId = 17,
            Title = "Anonymous submitted a crew proposal",
            ActionUrl = "/app/crew/proposals/list/pending"
        });

        subject.Should().BeNull();
    }
}
