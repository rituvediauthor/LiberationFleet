using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Notifications.Contracts;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;

namespace LiberationFleet.Server.Application.Features.Notifications;

/// <summary>
/// Fills <see cref="NotificationDto.ActorAvatarResourceId"/> with privilege-gated profile pics.
/// </summary>
public class NotificationAvatarHydrator(
    IUserRepository userRepository,
    ICrewRepository crewRepository,
    ICrewMembershipRepository membershipRepository,
    IMutualAidRepository mutualAidRepository,
    ContentTenureService contentTenureService,
    CrewAvatarVisibilityService crewAvatarVisibility)
{
    public Task HydrateAsync(NotificationDto dto, CancellationToken cancellationToken = default) =>
        HydrateAsync([dto], cancellationToken);

    public async Task HydrateAsync(
        IReadOnlyList<NotificationDto> items,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
        {
            return;
        }

        // Index-based: newly saved entities may still share Id=0 in tests/mocks.
        var subjectByIndex = new Dictionary<int, int>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var dto = items[i];
            var subjectUserId = NotificationAvatarRules.ResolveAvatarSubjectUserId(dto);
            if (subjectUserId.HasValue)
            {
                subjectByIndex[i] = subjectUserId.Value;
            }
            else
            {
                dto.ActorAvatarResourceId = null;
            }
        }

        if (subjectByIndex.Count == 0)
        {
            return;
        }

        var subjectUserIds = subjectByIndex.Values.Distinct().ToList();
        var avatars = await userRepository.GetAvatarResourceIdsAsync(subjectUserIds, cancellationToken);

        var crewIdsNeedingVisibility = subjectByIndex
            .Where(pair =>
                !NotificationAvatarRules.IsFriendsKind(items[pair.Key].Kind)
                && items[pair.Key].CrewId is > 0)
            .Select(pair => items[pair.Key].CrewId!.Value)
            .Distinct()
            .ToList();

        var allowedByCrew = new Dictionary<int, IReadOnlySet<int>>();
        foreach (var crewId in crewIdsNeedingVisibility)
        {
            allowedByCrew[crewId] = await crewAvatarVisibility.GetUsersAllowedToShowCrewAvatarAsync(
                crewId,
                cancellationToken);
        }

        // Membership subjects (e.g. kicked) may be inactive; allow when their row still qualifies.
        var supplementalAllowed = await ResolveSupplementalAllowedAsync(
            items,
            subjectByIndex,
            allowedByCrew,
            cancellationToken);

        foreach (var (index, subjectUserId) in subjectByIndex)
        {
            var dto = items[index];

            if (!avatars.TryGetValue(subjectUserId, out var avatarResourceId)
                || string.IsNullOrWhiteSpace(avatarResourceId))
            {
                dto.ActorAvatarResourceId = null;
                continue;
            }

            if (NotificationAvatarRules.IsFriendsKind(dto.Kind) || dto.CrewId is not > 0)
            {
                dto.ActorAvatarResourceId = avatarResourceId;
                continue;
            }

            var crewId = dto.CrewId.Value;
            var allowed = allowedByCrew.GetValueOrDefault(crewId);
            var canShow = allowed is not null && allowed.Contains(subjectUserId);
            if (!canShow
                && supplementalAllowed.TryGetValue(crewId, out var extra)
                && extra.Contains(subjectUserId))
            {
                canShow = true;
            }

            dto.ActorAvatarResourceId = canShow ? avatarResourceId : null;
        }
    }

    private async Task<Dictionary<int, HashSet<int>>> ResolveSupplementalAllowedAsync(
        IReadOnlyList<NotificationDto> items,
        IReadOnlyDictionary<int, int> subjectByIndex,
        IReadOnlyDictionary<int, IReadOnlySet<int>> allowedByCrew,
        CancellationToken cancellationToken)
    {
        var candidates = new List<(int CrewId, int UserId)>();
        foreach (var (index, subjectUserId) in subjectByIndex)
        {
            var dto = items[index];
            if (!NotificationAvatarRules.UsesRelatedEntityAsAvatarSubject(dto.Kind)
                || dto.CrewId is not > 0)
            {
                continue;
            }

            var crewId = dto.CrewId.Value;
            if (allowedByCrew.TryGetValue(crewId, out var allowed) && allowed.Contains(subjectUserId))
            {
                continue;
            }

            candidates.Add((crewId, subjectUserId));
        }

        var result = new Dictionary<int, HashSet<int>>();
        foreach (var group in candidates.Distinct().GroupBy(c => c.CrewId))
        {
            var crew = await crewRepository.GetByIdAsync(group.Key, cancellationToken);
            if (crew is null)
            {
                continue;
            }

            foreach (var (_, userId) in group)
            {
                if (!await CanShowAvatarForMembershipAsync(crew, userId, cancellationToken))
                {
                    continue;
                }

                if (!result.TryGetValue(crew.Id, out var set))
                {
                    set = [];
                    result[crew.Id] = set;
                }

                set.Add(userId);
            }
        }

        return result;
    }

    private async Task<bool> CanShowAvatarForMembershipAsync(
        Crew crew,
        int userId,
        CancellationToken cancellationToken)
    {
        var membership = await membershipRepository.GetMembershipAsync(userId, crew.Id, cancellationToken);
        if (membership is null)
        {
            return false;
        }

        var tenureDays = 0;
        if (!membership.IsOrganizer
            && !membership.CanAttachFiles
            && !membership.AttachmentsDenied
            && crew.AllowCrewmateFileAttachments
            && crew.MinimumCrewmateTenureDaysForAttachments > 0)
        {
            var tenureByUser = await contentTenureService.GetCrewTenureDaysForUsersAsync(
                [userId],
                crew.Id,
                cancellationToken);
            tenureDays = tenureByUser.GetValueOrDefault(userId);
        }

        var lifetime = membership.LifetimeContributionOverride ?? 0m;
        if (!membership.IsOrganizer
            && !membership.CanAttachFiles
            && !membership.AttachmentsDenied
            && crew.AllowCrewmateFileAttachments
            && membership.LifetimeContributionOverride is null
            && crew.MinimumContributionForAttachments > 0m)
        {
            var lifetimeByUser = await mutualAidRepository.GetLifetimeContributionsForUsersAsync(
                crew.Id,
                [userId],
                cancellationToken: cancellationToken);
            lifetime = lifetimeByUser.GetValueOrDefault(userId);
        }

        return CrewContentPermissionService.CanAttachFilesToCrewContent(
            crew,
            membership,
            lifetime,
            tenureDays);
    }
}
