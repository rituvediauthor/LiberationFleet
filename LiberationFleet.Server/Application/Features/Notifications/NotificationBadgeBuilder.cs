using LiberationFleet.Server.Application.Features.Notifications.Contracts;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Notifications;

public static class NotificationBadgeBuilder
{
    private static readonly string[] AreaKeys =
    [
        "crewChats", "fleetChats",
        "crewForums", "fleetForums",
        "crewProposals", "fleetProposals",
        "crewGiftLog", "fleetGiftLog",
        "crewEmergency",
        "crewRules", "fleetRules",
        "crewSettings", "fleetSettings",
        "crewLibrary",
        "crewCrewmates", "fleetCrewmates",
        "userInvitations",
        "friends",
        "fleet"
    ];

    public static NotificationBadgeSummaryResponse Build(
        IReadOnlyList<Notification> notifications,
        IReadOnlyList<UserNotificationPreference> preferences,
        IReadOnlyList<UserMutedContent> mutedContents,
        IReadOnlyList<UserHiddenContent> hiddenContents,
        IReadOnlySet<int> hiddenUserIds)
    {
        var disabledKinds = preferences
            .Where(p => !p.IsEnabled)
            .Select(p => p.Kind)
            .ToHashSet();

        var utcNow = DateTime.UtcNow;
        var activeMutes = mutedContents
            .Where(m => MuteDurationCalculator.IsActive(m.MutedUntil, utcNow))
            .ToList();

        var mutedChatRoomIds = activeMutes
            .Where(m => m.ContentType == MutedContentType.ChatRoom)
            .Select(m => m.ResourceId)
            .ToHashSet();
        var mutedForumIds = activeMutes
            .Where(m => m.ContentType == MutedContentType.Forum)
            .Select(m => m.ResourceId)
            .ToHashSet();
        var mutedFriendIds = activeMutes
            .Where(m => m.ContentType == MutedContentType.Friend)
            .Select(m => m.ResourceId)
            .ToHashSet();
        var mutedCrewSpaceIds = activeMutes
            .Where(m => m.ContentType == MutedContentType.CrewSpace)
            .Select(m => m.ResourceId)
            .ToHashSet();
        var mutedFleetSpaceIds = activeMutes
            .Where(m => m.ContentType == MutedContentType.FleetSpace)
            .Select(m => m.ResourceId)
            .ToHashSet();
        var mutedCrewChatsIds = activeMutes
            .Where(m => m.ContentType == MutedContentType.CrewChats)
            .Select(m => m.ResourceId)
            .ToHashSet();
        var mutedFleetChatsIds = activeMutes
            .Where(m => m.ContentType == MutedContentType.FleetChats)
            .Select(m => m.ResourceId)
            .ToHashSet();
        var hiddenChatRoomIds = hiddenContents
            .Where(h => h.ContentType == MutedContentType.ChatRoom)
            .Select(h => h.ResourceId)
            .ToHashSet();
        var hiddenForumIds = hiddenContents
            .Where(h => h.ContentType == MutedContentType.Forum)
            .Select(h => h.ResourceId)
            .ToHashSet();

        var areaCounts = AreaKeys.ToDictionary(key => key, _ => 0);
        var resourceCounts = new Dictionary<string, int>();
        var visibleUnread = 0;

        foreach (var notification in notifications)
        {
            if (ShouldExclude(
                    notification,
                    disabledKinds,
                    mutedChatRoomIds,
                    mutedForumIds,
                    mutedFriendIds,
                    mutedCrewSpaceIds,
                    mutedFleetSpaceIds,
                    mutedCrewChatsIds,
                    mutedFleetChatsIds,
                    hiddenChatRoomIds,
                    hiddenForumIds,
                    hiddenUserIds))
            {
                continue;
            }

            visibleUnread++;

            var area = ResolveArea(notification);
            if (area is not null && areaCounts.ContainsKey(area))
            {
                areaCounts[area]++;
            }

            foreach (var key in ResolveResourceKeys(notification))
            {
                resourceCounts[key] = resourceCounts.GetValueOrDefault(key) + 1;
            }
        }

        return new NotificationBadgeSummaryResponse
        {
            Success = true,
            Message = "Badge summary loaded.",
            UnreadCount = visibleUnread,
            AreaCounts = areaCounts,
            ResourceCounts = resourceCounts
        };
    }

    private static bool ShouldExclude(
        Notification notification,
        HashSet<NotificationKind> disabledKinds,
        HashSet<int> mutedChatRoomIds,
        HashSet<int> mutedForumIds,
        HashSet<int> mutedFriendIds,
        HashSet<int> mutedCrewSpaceIds,
        HashSet<int> mutedFleetSpaceIds,
        HashSet<int> mutedCrewChatsIds,
        HashSet<int> mutedFleetChatsIds,
        HashSet<int> hiddenChatRoomIds,
        HashSet<int> hiddenForumIds,
        IReadOnlySet<int> hiddenUserIds)
    {
        if (disabledKinds.Contains(notification.Kind))
        {
            return true;
        }

        if (IsSpaceMuted(notification, mutedCrewSpaceIds, mutedFleetSpaceIds))
        {
            return true;
        }

        if (IsChatsMuted(notification, mutedCrewChatsIds, mutedFleetChatsIds))
        {
            return true;
        }

        if (notification.ActorUserId.HasValue
            && hiddenUserIds.Contains(notification.ActorUserId.Value)
            && !NotificationActorPrivacy.ShouldOmitActorIdentity(notification))
        {
            return true;
        }

        if ((notification.Kind == NotificationKind.NewChatMessage
                || notification.Kind == NotificationKind.NewFleetChatMessage
                || notification.Kind == NotificationKind.ChatMessageLiked)
            && IsMutedOrHiddenChatRoom(notification, mutedChatRoomIds, hiddenChatRoomIds))
        {
            return true;
        }

        if (IsForumKind(notification.Kind)
            && IsMutedOrHiddenForum(notification, mutedForumIds, hiddenForumIds))
        {
            return true;
        }

        if (IsMentionKind(notification.Kind)
            && IsForumPath(notification.ActionUrl)
            && IsMutedOrHiddenForum(notification, mutedForumIds, hiddenForumIds))
        {
            return true;
        }

        if (notification.Kind == NotificationKind.NewDirectMessage
            && notification.ActorUserId.HasValue
            && mutedFriendIds.Contains(notification.ActorUserId.Value))
        {
            return true;
        }

        return false;
    }

    private static bool IsSpaceMuted(
        Notification notification,
        HashSet<int> mutedCrewSpaceIds,
        HashSet<int> mutedFleetSpaceIds)
    {
        var path = NotificationLegacySupport.PathPrefix(notification.ActionUrl);
        if (path.StartsWith("/app/crew/forums/", StringComparison.Ordinal)
            && notification.CrewId is int crewId
            && mutedCrewSpaceIds.Contains(crewId))
        {
            return true;
        }

        return path.StartsWith("/app/fleet/forums/", StringComparison.Ordinal)
            && mutedFleetSpaceIds.Count > 0;
    }

    private static bool IsChatsMuted(
        Notification notification,
        HashSet<int> mutedCrewChatsIds,
        HashSet<int> mutedFleetChatsIds)
    {
        var path = NotificationLegacySupport.PathPrefix(notification.ActionUrl);
        if (path.StartsWith("/app/crew/chats/", StringComparison.Ordinal)
            && notification.CrewId is int crewId
            && mutedCrewChatsIds.Contains(crewId))
        {
            return true;
        }

        return path.StartsWith("/app/fleet/chats/", StringComparison.Ordinal)
            && mutedFleetChatsIds.Count > 0;
    }

    private static bool IsMutedOrHiddenChatRoom(
        Notification notification,
        HashSet<int> mutedChatRoomIds,
        HashSet<int> hiddenChatRoomIds)
    {
        var path = NotificationLegacySupport.PathPrefix(notification.ActionUrl);
        if ((TryExtractPathId(path, "/app/crew/chats/", out var roomId)
                || TryExtractPathId(path, "/app/fleet/chats/", out roomId))
            && (mutedChatRoomIds.Contains(roomId) || hiddenChatRoomIds.Contains(roomId)))
        {
            return true;
        }

        if (notification.SecondaryEntityId.HasValue
            && (mutedChatRoomIds.Contains(notification.SecondaryEntityId.Value)
                || hiddenChatRoomIds.Contains(notification.SecondaryEntityId.Value)))
        {
            return true;
        }

        return notification.RelatedEntityId.HasValue
            && (mutedChatRoomIds.Contains(notification.RelatedEntityId.Value)
                || hiddenChatRoomIds.Contains(notification.RelatedEntityId.Value));
    }

    private static bool IsMutedOrHiddenForum(
        Notification notification,
        HashSet<int> mutedForumIds,
        HashSet<int> hiddenForumIds)
    {
        var path = NotificationLegacySupport.PathPrefix(notification.ActionUrl);
        if ((TryExtractPathId(path, "/app/crew/forums/", out var forumId)
                || TryExtractPathId(path, "/app/fleet/forums/", out forumId))
            && (mutedForumIds.Contains(forumId) || hiddenForumIds.Contains(forumId)))
        {
            return true;
        }

        // Only match entity ids against forum mutes when the URL is a forum path,
        // to avoid colliding proposal/chat ids with muted forum post ids.
        if (!IsForumPath(notification.ActionUrl))
        {
            return false;
        }

        if (notification.SecondaryEntityId.HasValue
            && (mutedForumIds.Contains(notification.SecondaryEntityId.Value)
                || hiddenForumIds.Contains(notification.SecondaryEntityId.Value)))
        {
            return true;
        }

        return notification.RelatedEntityId.HasValue
            && (mutedForumIds.Contains(notification.RelatedEntityId.Value)
                || hiddenForumIds.Contains(notification.RelatedEntityId.Value));
    }

    private static bool IsForumPath(string actionUrl)
    {
        var path = NotificationLegacySupport.PathPrefix(actionUrl);
        return path.StartsWith("/app/crew/forums/", StringComparison.Ordinal)
            || path.StartsWith("/app/fleet/forums/", StringComparison.Ordinal);
    }

    /// <summary>True forum activity kinds (not mentions or proposal replies).</summary>
    private static bool IsForumKind(NotificationKind kind) =>
        kind is NotificationKind.NewForumPost
            or NotificationKind.NewForumComment
            or NotificationKind.NewReply
            or NotificationKind.NewFleetForumPost
            or NotificationKind.NewFleetForumComment
            or NotificationKind.NewFleetReply
            or NotificationKind.ForumPostLiked
            or NotificationKind.ForumCommentLiked
            or NotificationKind.FleetForumPostLiked
            or NotificationKind.FleetForumCommentLiked
            or NotificationKind.ForumEventReminder
            or NotificationKind.FleetForumEventReminder;

    private static bool IsMentionKind(NotificationKind kind) =>
        kind is NotificationKind.Mention or NotificationKind.FleetMention;

    private static string? ResolveArea(Notification notification)
    {
        var path = NotificationLegacySupport.PathPrefix(notification.ActionUrl);

        if (path.StartsWith("/app/crew/invitations", StringComparison.Ordinal))
        {
            return "userInvitations";
        }

        if (path.StartsWith("/app/friends", StringComparison.Ordinal))
        {
            return "friends";
        }

        if (path.StartsWith("/app/crew/chats/", StringComparison.Ordinal))
        {
            return "crewChats";
        }

        if (path.StartsWith("/app/fleet/chats/", StringComparison.Ordinal))
        {
            return "fleetChats";
        }

        if (path.StartsWith("/app/crew/forums/", StringComparison.Ordinal))
        {
            return "crewForums";
        }

        if (path.StartsWith("/app/fleet/forums/", StringComparison.Ordinal))
        {
            return "fleetForums";
        }

        if (path.StartsWith("/app/crew/proposals", StringComparison.Ordinal))
        {
            return "crewProposals";
        }

        if (path.StartsWith("/app/fleet/proposals", StringComparison.Ordinal))
        {
            return "fleetProposals";
        }

        if (path.StartsWith("/app/crew/library-of-things", StringComparison.Ordinal))
        {
            return "crewLibrary";
        }

        if (path.StartsWith("/app/crew/rules", StringComparison.Ordinal))
        {
            return "crewRules";
        }

        if (path.StartsWith("/app/fleet/rules", StringComparison.Ordinal))
        {
            return "fleetRules";
        }

        if (path.Equals("/app/crew/edit", StringComparison.Ordinal))
        {
            return "crewSettings";
        }

        if (path.Equals("/app/fleet/edit", StringComparison.Ordinal))
        {
            return "fleetSettings";
        }

        if (path.StartsWith("/app/crew/crewmates", StringComparison.Ordinal))
        {
            return "crewCrewmates";
        }

        if (path.StartsWith("/app/fleet/crews", StringComparison.Ordinal))
        {
            return "fleetCrewmates";
        }

        if (path.StartsWith("/app/crew/emergency-requests", StringComparison.Ordinal)
            || path.StartsWith("/app/crew/battle-quarters", StringComparison.Ordinal))
        {
            return "crewGiftLog";
        }

        if (path == "/app/crew/gift-log"
            || path.StartsWith("/app/crew/gift-log/", StringComparison.Ordinal)
            || path.StartsWith("/app/crew/season-setup", StringComparison.Ordinal)
            || path.StartsWith("/app/crew/join-season", StringComparison.Ordinal))
        {
            return "crewGiftLog";
        }

        if (path == "/app/fleet/gift-log"
            || path.StartsWith("/app/fleet/emergency", StringComparison.Ordinal))
        {
            return "fleetGiftLog";
        }

        if (path.StartsWith("/app/fleet/", StringComparison.Ordinal))
        {
            return "fleet";
        }

        return notification.Kind switch
        {
            NotificationKind.NewChatMessage => "crewChats",
            NotificationKind.NewFleetChatMessage => "fleetChats",
            NotificationKind.NewForumPost or NotificationKind.NewForumComment or NotificationKind.NewReply
                or NotificationKind.ForumPostLiked or NotificationKind.ForumCommentLiked
                or NotificationKind.ForumEventReminder => "crewForums",
            NotificationKind.Mention when IsForumPath(notification.ActionUrl) => "crewForums",
            NotificationKind.NewFleetForumPost or NotificationKind.NewFleetForumComment
                or NotificationKind.NewFleetReply
                or NotificationKind.FleetForumPostLiked or NotificationKind.FleetForumCommentLiked
                or NotificationKind.FleetForumEventReminder => "fleetForums",
            NotificationKind.FleetMention when IsForumPath(notification.ActionUrl) => "fleetForums",
            NotificationKind.NewProposal or NotificationKind.ProposalRejected or NotificationKind.ProposalAccepted
                or NotificationKind.NewProposalReply or NotificationKind.CrewJoinSwitchOffer => "crewProposals",
            NotificationKind.NewFleetProposal or NotificationKind.FleetProposalAccepted
                or NotificationKind.FleetProposalRejected or NotificationKind.NewFleetProposalReply => "fleetProposals",
            NotificationKind.NewGifts or NotificationKind.GiftReceivedByMe or NotificationKind.IntermediaryGift
                or NotificationKind.NewCycle or NotificationKind.NewSeason
                or NotificationKind.SurvivalThresholdsRefreshed
                or NotificationKind.NewGiftComment or NotificationKind.NewGiftReply
                or NotificationKind.GiftEntryLiked or NotificationKind.GiftCommentLiked => "crewGiftLog",
            NotificationKind.NewEmergencyRequest => "crewGiftLog",
            NotificationKind.NewFleetGifts or NotificationKind.FleetGiftReceivedByMe
                or NotificationKind.FleetIntermediaryGift => "fleetGiftLog",
            NotificationKind.NewRule or NotificationKind.RuleDeleted or NotificationKind.RuleEdited => "crewRules",
            NotificationKind.NewFleetRule or NotificationKind.FleetRuleDeleted
                or NotificationKind.FleetRuleEdited => "fleetRules",
            NotificationKind.CrewSettingChanged => "crewSettings",
            NotificationKind.FleetSettingChanged => "fleetSettings",
            NotificationKind.NewCrewmate or NotificationKind.CrewmateKicked or NotificationKind.CrewmateRejoinAllowed
                or NotificationKind.JoinRequestFromPerson => "crewCrewmates",
            NotificationKind.JoinRequestFromCrew => "userInvitations",
            NotificationKind.NewLibraryRequest or NotificationKind.LibraryRequestDenied or NotificationKind.LibraryRequestCompleted
                or NotificationKind.NewLibraryRequestMessage or NotificationKind.LibraryUnitBrokenReported
                or NotificationKind.LibraryUnitBrokenConfirmed or NotificationKind.LibraryUnitReportedFixed
                or NotificationKind.LibraryTaskScheduleChanged
                or NotificationKind.LibraryTaskCompletionSubmitted => "crewLibrary",
            NotificationKind.FriendRequest or NotificationKind.FriendRequestAccepted
                or NotificationKind.NewDirectMessage => "friends",
            _ => null
        };
    }

    private static IEnumerable<string> ResolveResourceKeys(Notification notification)
    {
        var path = NotificationLegacySupport.PathPrefix(notification.ActionUrl);
        var keys = new List<string>();

        if (TryExtractPathId(path, "/app/crew/chats/", out var chatRoomId)
            || TryExtractPathId(path, "/app/fleet/chats/", out chatRoomId))
        {
            keys.Add($"chat:{chatRoomId}");
        }

        if (TryExtractPathId(path, "/app/crew/forums/", out var forumPostId)
            || TryExtractPathId(path, "/app/fleet/forums/", out forumPostId))
        {
            keys.Add($"forum:{forumPostId}");
        }
        else if (notification.RelatedEntityId.HasValue && IsForumKind(notification.Kind))
        {
            keys.Add($"forum:{notification.RelatedEntityId.Value}");
        }

        if (TryExtractPathId(path, "/app/crew/proposals/", out var proposalId)
            || TryExtractPathId(path, "/app/fleet/proposals/", out proposalId))
        {
            if (!path.Contains("/list/", StringComparison.Ordinal))
            {
                keys.Add($"proposal:{proposalId}");
            }
        }
        else if (notification.RelatedEntityId.HasValue
                 && (IsProposalKind(notification.Kind)
                     || NotificationLegacySupport.IsProposalReplyNotification(notification)))
        {
            keys.Add($"proposal:{notification.RelatedEntityId.Value}");
        }

        if (path.Contains("/app/crew/proposals/list/", StringComparison.Ordinal)
            || path.Contains("/app/fleet/proposals/list/", StringComparison.Ordinal))
        {
            var status = path.Split('/').LastOrDefault()?.ToLowerInvariant();
            if (status is "approved" or "pending" or "rejected")
            {
                keys.Add($"proposal-status:{status}");
            }
        }
        else
        {
            var statusKey = notification.Kind switch
            {
                NotificationKind.NewProposal or NotificationKind.NewFleetProposal => "pending",
                NotificationKind.ProposalAccepted or NotificationKind.FleetProposalAccepted => "approved",
                NotificationKind.ProposalRejected or NotificationKind.FleetProposalRejected => "rejected",
                _ => null
            };
            if (statusKey is not null)
            {
                keys.Add($"proposal-status:{statusKey}");
            }
        }

        if (path.StartsWith("/app/crew/library-of-things/requests/", StringComparison.Ordinal))
        {
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var requestsIndex = Array.IndexOf(segments, "requests");
            if (requestsIndex >= 0 && requestsIndex + 1 < segments.Length && int.TryParse(segments[requestsIndex + 1], out var requestId))
            {
                keys.Add($"library-request:{requestId}");
            }
        }

        switch (notification.Kind)
        {
            case NotificationKind.NewLibraryRequest:
                keys.Add("library-section:requests");
                break;
            case NotificationKind.LibraryRequestDenied:
            case NotificationKind.LibraryRequestCompleted:
                keys.Add("library-section:requests-mine");
                break;
            case NotificationKind.NewLibraryRequestMessage:
                if (notification.RelatedEntityId.HasValue)
                {
                    keys.Add($"library-request:{notification.RelatedEntityId.Value}");
                }
                break;
            case NotificationKind.LibraryUnitBrokenReported:
            case NotificationKind.LibraryUnitBrokenConfirmed:
            case NotificationKind.LibraryUnitReportedFixed:
                keys.Add("library-section:mine");
                break;
            case NotificationKind.LibraryTaskScheduleChanged:
            case NotificationKind.LibraryTaskCompletionSubmitted:
                keys.Add("library-section:tasks");
                if (notification.RelatedEntityId.HasValue)
                {
                    keys.Add($"library-task:{notification.RelatedEntityId.Value}");
                }
                break;
            case NotificationKind.NewDirectMessage:
            case NotificationKind.FriendRequest:
                if (notification.ActorUserId.HasValue)
                {
                    keys.Add($"friend:{notification.ActorUserId.Value}");
                }
                break;
        }

        return keys.Distinct();
    }

    private static bool IsProposalKind(NotificationKind kind) =>
        kind is NotificationKind.NewProposal
            or NotificationKind.NewFleetProposal
            or NotificationKind.ProposalRejected
            or NotificationKind.ProposalAccepted
            or NotificationKind.FleetProposalAccepted
            or NotificationKind.FleetProposalRejected
            or NotificationKind.NewProposalReply
            or NotificationKind.NewFleetProposalReply;

    private static bool TryExtractPathId(string path, string prefix, out int id)
    {
        id = 0;
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var remainder = path[prefix.Length..];
        var segment = remainder.Split('/')[0];
        return int.TryParse(segment, out id);
    }
}
