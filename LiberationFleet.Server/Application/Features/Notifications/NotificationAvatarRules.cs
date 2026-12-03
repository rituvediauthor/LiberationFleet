using LiberationFleet.Server.Application.Features.Notifications.Contracts;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Notifications;

/// <summary>
/// Which notifications show a person avatar (vs system), and which user that picture belongs to.
/// </summary>
public static class NotificationAvatarRules
{
    public static bool IsSystemKind(NotificationKind kind) =>
        kind is NotificationKind.NewSeason
            or NotificationKind.NewCycle
            or NotificationKind.SurvivalThresholdsRefreshed;

    public static bool UsesRelatedEntityAsAvatarSubject(NotificationKind kind) =>
        kind is NotificationKind.NewCrewmate
            or NotificationKind.CrewmateKicked
            or NotificationKind.CrewmateRejoinAllowed;

    public static bool IsFriendsKind(NotificationKind kind) =>
        kind is NotificationKind.FriendRequest
            or NotificationKind.FriendRequestAccepted
            or NotificationKind.NewDirectMessage;

    /// <summary>
    /// User whose profile picture should appear on the notification, or null when none
    /// (system / anonymous). Callers still show a default glyph for non-system kinds.
    /// </summary>
    public static int? ResolveAvatarSubjectUserId(NotificationDto dto)
    {
        if (IsSystemKind(dto.Kind))
        {
            return null;
        }

        if (NotificationActorPrivacy.ShouldOmitActorIdentity(dto.Kind, dto.ActionUrl, dto.Title))
        {
            return null;
        }

        if (UsesRelatedEntityAsAvatarSubject(dto.Kind) && dto.RelatedEntityId is > 0)
        {
            return dto.RelatedEntityId;
        }

        return dto.ActorUserId is > 0 ? dto.ActorUserId : null;
    }
}
