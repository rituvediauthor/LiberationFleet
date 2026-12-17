using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using FluentAssertions;

namespace LiberationFleet.Server.Tests.Application.Features.Notifications;

public class NotificationBadgeBuilderTests
{
    [Fact]
    public void Build_ExcludesDisabledKindsFromUnreadAndAreas()
    {
        var notifications = new[]
        {
            Notification(1, NotificationKind.NewChatMessage, "/app/crew/chats/5"),
            Notification(2, NotificationKind.NewForumPost, "/app/crew/forums/9")
        };
        var preferences = new[]
        {
            new UserNotificationPreference { Kind = NotificationKind.NewChatMessage, IsEnabled = false }
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            preferences,
            Array.Empty<UserMutedContent>(),
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.UnreadCount.Should().Be(1);
        summary.AreaCounts["crewChats"].Should().Be(0);
        summary.AreaCounts["crewForums"].Should().Be(1);
    }

    [Fact]
    public void Build_MapsCrewInvitationToUserInvitationsArea()
    {
        var notifications = new[]
        {
            Notification(
                1,
                NotificationKind.JoinRequestFromCrew,
                "/app/crew/invitations/42",
                relatedEntityId: 42)
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            Array.Empty<UserMutedContent>(),
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.UnreadCount.Should().Be(1);
        summary.AreaCounts["userInvitations"].Should().Be(1);
        summary.AreaCounts.ContainsKey("fleetCrewmates").Should().BeTrue();
        summary.AreaCounts["fleetCrewmates"].Should().Be(0);
        summary.AreaCounts.ContainsKey("fleetLibrary").Should().BeFalse();
    }

    [Fact]
    public void Build_DoesNotDropProposalReplyWhenForumIsMuted()
    {
        var notifications = new[]
        {
            Notification(
                1,
                NotificationKind.NewProposalReply,
                "/app/crew/proposals/7?commentId=3",
                relatedEntityId: 7,
                secondaryEntityId: 3)
        };
        var muted = new[]
        {
            new UserMutedContent { ContentType = MutedContentType.Forum, ResourceId = 7 }
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            muted,
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.UnreadCount.Should().Be(1);
        summary.AreaCounts["crewProposals"].Should().Be(1);
        summary.ResourceCounts["proposal:7"].Should().Be(1);
    }

    [Fact]
    public void Build_ExcludesMutedForumPost()
    {
        var notifications = new[]
        {
            Notification(1, NotificationKind.NewForumComment, "/app/crew/forums/11", relatedEntityId: 11)
        };
        var muted = new[]
        {
            new UserMutedContent { ContentType = MutedContentType.Forum, ResourceId = 11 }
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            muted,
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.UnreadCount.Should().Be(0);
    }

    [Fact]
    public void GetKindCategory_JoinRequestFromCrew_IsCrew()
    {
        NotificationService.GetKindCategory(NotificationKind.JoinRequestFromCrew).Should().Be("Crew");
    }

    [Fact]
    public void CategoryMapper_MapsProposalRepliesToProposals()
    {
        NotificationCategoryMapper.ToFilterCategory(NotificationKind.NewProposalReply)
            .Should().Be(NotificationFilterCategory.Proposals);
        NotificationCategoryMapper.ToFilterCategory(NotificationKind.NewFleetProposalReply)
            .Should().Be(NotificationFilterCategory.Proposals);
        NotificationCategoryMapper.ToFilterCategory(NotificationKind.NewReply)
            .Should().Be(NotificationFilterCategory.Comments);
    }

    [Fact]
    public void Build_MapsEmergencyRequestToCrewGiftLogArea()
    {
        var notifications = new[]
        {
            Notification(
                1,
                NotificationKind.NewEmergencyRequest,
                "/app/crew/emergency-requests/9?highlightId=9",
                relatedEntityId: 9)
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            Array.Empty<UserMutedContent>(),
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.UnreadCount.Should().Be(1);
        // Emergency requests / Battle Quarters badges roll into gift-log after Sea Monsters migration.
        summary.AreaCounts["crewGiftLog"].Should().Be(1);
        summary.AreaCounts["crewEmergency"].Should().Be(0);
    }

    [Fact]
    public void Build_MapsProposalAcceptedToApprovedStatusBadge()
    {
        var notifications = new[]
        {
            Notification(
                1,
                NotificationKind.ProposalAccepted,
                "/app/crew/proposals/list/approved?highlightId=42",
                relatedEntityId: 42)
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            Array.Empty<UserMutedContent>(),
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.AreaCounts["crewProposals"].Should().Be(1);
        summary.ResourceCounts["proposal-status:approved"].Should().Be(1);
        summary.ResourceCounts["proposal:42"].Should().Be(1);
    }

    [Fact]
    public void CategoryMapper_MapsLegacyProposalReplyByUrlToProposals()
    {
        var notification = new Notification
        {
            Kind = NotificationKind.NewReply,
            ActionUrl = "/app/crew/proposals/7?commentId=3"
        };

        NotificationCategoryMapper.MatchesCategory(notification, NotificationFilterCategory.Proposals)
            .Should().BeTrue();
        NotificationCategoryMapper.MatchesCategory(notification, NotificationFilterCategory.Comments)
            .Should().BeFalse();
    }

    [Fact]
    public void LegacySupport_ExpandDisabledKinds_LinksSplitReplyPreferences()
    {
        var expanded = NotificationLegacySupport.ExpandDisabledKinds([NotificationKind.NewReply]);
        expanded.Should().Contain(NotificationKind.NewProposalReply);

        expanded = NotificationLegacySupport.ExpandDisabledKinds([NotificationKind.NewFleetProposalReply]);
        expanded.Should().Contain(NotificationKind.NewFleetReply);
    }

    [Fact]
    public void Build_DoesNotDropAnonymousChatNotificationFromHiddenActor()
    {
        var notifications = new[]
        {
            new Notification
            {
                Id = 1,
                UserId = 1,
                Kind = NotificationKind.NewChatMessage,
                Title = "Anonymous posted in General",
                Body = "hello",
                ActionUrl = "/app/crew/chats/5?messageId=9",
                ActorUserId = 99,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            }
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            Array.Empty<UserMutedContent>(),
            Array.Empty<UserHiddenContent>(),
            hiddenUserIds: new HashSet<int> { 99 });

        summary.UnreadCount.Should().Be(1);
        summary.AreaCounts["crewChats"].Should().Be(1);
    }

    [Fact]
    public void Build_ExcludesCrewPostNotificationsWhenCrewSpaceIsMuted()
    {
        var notifications = new[]
        {
            new Notification
            {
                Id = 1,
                UserId = 1,
                CrewId = 4,
                Kind = NotificationKind.NewForumComment,
                Title = "Comment",
                Body = "body",
                ActionUrl = "/app/crew/forums/9?commentId=3",
                RelatedEntityId = 9,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            }
        };
        var muted = new[]
        {
            new UserMutedContent { ContentType = MutedContentType.CrewSpace, ResourceId = 4 }
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            muted,
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.UnreadCount.Should().Be(0);
        summary.AreaCounts["crewForums"].Should().Be(0);
    }

    [Fact]
    public void Build_ExcludesCrewChatNotificationsWhenCrewChatsAreMuted()
    {
        var notifications = new[]
        {
            new Notification
            {
                Id = 1,
                UserId = 1,
                CrewId = 4,
                Kind = NotificationKind.NewChatMessage,
                Title = "Chat",
                Body = "body",
                ActionUrl = "/app/crew/chats/5?messageId=9",
                RelatedEntityId = 9,
                SecondaryEntityId = 5,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            },
            new Notification
            {
                Id = 2,
                UserId = 1,
                CrewId = 4,
                Kind = NotificationKind.ChatMessageLiked,
                Title = "Liked",
                Body = "body",
                ActionUrl = "/app/crew/chats/5?highlightId=9",
                RelatedEntityId = 9,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            }
        };
        var muted = new[]
        {
            new UserMutedContent { ContentType = MutedContentType.CrewChats, ResourceId = 4 }
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            muted,
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.UnreadCount.Should().Be(0);
        summary.AreaCounts["crewChats"].Should().Be(0);
    }

    [Fact]
    public void Build_ExcludesFleetChatNotificationsWhenFleetChatsAreMuted()
    {
        var notifications = new[]
        {
            new Notification
            {
                Id = 1,
                UserId = 1,
                CrewId = 4,
                Kind = NotificationKind.NewFleetChatMessage,
                Title = "Fleet chat",
                Body = "body",
                ActionUrl = "/app/fleet/chats/8?messageId=3",
                RelatedEntityId = 3,
                SecondaryEntityId = 8,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            }
        };
        var muted = new[]
        {
            new UserMutedContent { ContentType = MutedContentType.FleetChats, ResourceId = 2 }
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            muted,
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.UnreadCount.Should().Be(0);
        summary.AreaCounts["fleetChats"].Should().Be(0);
    }

    [Fact]
    public void Build_IgnoresExpiredMutes()
    {
        var notifications = new[]
        {
            Notification(1, NotificationKind.NewChatMessage, "/app/crew/chats/5", relatedEntityId: 5)
        };
        var muted = new[]
        {
            new UserMutedContent
            {
                ContentType = MutedContentType.ChatRoom,
                ResourceId = 5,
                MutedUntil = DateTime.UtcNow.AddMinutes(-1)
            }
        };

        var summary = NotificationBadgeBuilder.Build(
            notifications,
            Array.Empty<UserNotificationPreference>(),
            muted,
            Array.Empty<UserHiddenContent>(),
            new HashSet<int>());

        summary.UnreadCount.Should().Be(1);
    }

    private static Notification Notification(
        int id,
        NotificationKind kind,
        string actionUrl,
        int? relatedEntityId = null,
        int? secondaryEntityId = null) =>
        new()
        {
            Id = id,
            UserId = 1,
            Kind = kind,
            Title = kind.ToString(),
            Body = "body",
            ActionUrl = actionUrl,
            RelatedEntityId = relatedEntityId,
            SecondaryEntityId = secondaryEntityId,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };
}
