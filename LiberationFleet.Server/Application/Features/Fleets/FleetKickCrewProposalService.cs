using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Application.Features.Proposals;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Fleets;

public sealed class FleetKickCrewResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public int ProposalId { get; init; }

    public static FleetKickCrewResult Succeeded(int proposalId, string message) =>
        new() { Success = true, Message = message, ProposalId = proposalId };

    public static FleetKickCrewResult Failed(string message, int proposalId = 0) =>
        new() { Success = false, Message = message, ProposalId = proposalId };
}

public class FleetKickCrewProposalService(
    IProposalRepository proposalRepository,
    IFleetRepository fleetRepository,
    ICrewRepository crewRepository,
    ICrewMembershipRepository membershipRepository,
    IGiftRepository giftRepository,
    IUserRepository userRepository,
    ContentTenureService contentTenureService,
    NotificationService notificationService,
    IUnitOfWork unitOfWork)
{
    public async Task<FleetKickCrewResult> CreateAsync(
        int fleetId,
        int authorUserId,
        int targetCrewId,
        string? reason,
        CancellationToken cancellationToken)
    {
        var fleet = await fleetRepository.GetByIdAsync(fleetId, cancellationToken);
        if (fleet is null)
        {
            return FleetKickCrewResult.Failed("Fleet not found.");
        }

        var authorMembership = await membershipRepository.GetActiveMembershipAsync(authorUserId, cancellationToken);
        if (authorMembership is null)
        {
            return FleetKickCrewResult.Failed("You are not in a crew.");
        }

        if (!await fleetRepository.IsCrewInFleetAsync(authorMembership.CrewId, fleetId, cancellationToken))
        {
            return FleetKickCrewResult.Failed("Your crew is not in this fleet.");
        }

        var (canPropose, proposeError) = await ProposalCreationAuthorization.EnsureFleetMemberCanCreateAsync(
            fleet,
            authorMembership,
            authorMembership.Crew,
            giftRepository,
            contentTenureService,
            cancellationToken);
        if (!canPropose)
        {
            return FleetKickCrewResult.Failed(
                proposeError ?? "You are not allowed to create fleet proposals yet.");
        }

        if (!await fleetRepository.IsCrewInFleetAsync(targetCrewId, fleetId, cancellationToken))
        {
            return FleetKickCrewResult.Failed("That crew is not in this fleet.");
        }

        var existing = await proposalRepository.GetPendingFleetKickCrewAsync(fleetId, targetCrewId, cancellationToken);
        if (existing is not null)
        {
            return FleetKickCrewResult.Failed("A kick proposal for this crew is already pending.", existing.ProposalId);
        }

        var targetCrew = await crewRepository.GetByIdAsync(targetCrewId, cancellationToken);
        if (targetCrew is null)
        {
            return FleetKickCrewResult.Failed("Crew not found.");
        }

        var utcNow = DateTime.UtcNow;
        var proposal = new Proposal
        {
            FleetId = fleetId,
            AuthorUserId = authorUserId,
            Kind = ProposalKind.FleetKickCrew,
            CreatedAt = utcNow,
            LastActivityAt = utcNow
        };

        await ProposalVotingService.ApplyTimerRulesOnCreateAsync(
            proposal, utcNow, crewRepository, fleetRepository, cancellationToken);
        await proposalRepository.AddProposalAsync(proposal, cancellationToken);
        await proposalRepository.AddFleetKickCrewAsync(new ProposalFleetKickCrew
        {
            Proposal = proposal,
            TargetCrewId = targetCrewId,
            Reason = reason?.Trim(),
            Title = $"Remove {targetCrew.Name} from the fleet",
            Description = string.IsNullOrWhiteSpace(reason)
                ? $"Remove crew {targetCrew.Name} from this fleet.\nThey will lose fleet chats, posts, and Library of Things access with other member crews."
                : $"Remove crew {targetCrew.Name} from this fleet.\nThey will lose fleet chats, posts, and Library of Things access with other member crews.\nReason: {reason.Trim()}"
        }, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await ProposalVotingService.EnsureAuthorApproveVoteAsync(
            proposalRepository,
            proposal,
            utcNow,
            cancellationToken);
        var statusBefore = proposal.Status;
        await ProposalVotingService.RecalculateAfterAuthorVoteAsync(
            proposal,
            proposalRepository,
            fleetRepository,
            crewRepository,
            utcNow,
            cancellationToken);
        if (statusBefore != ProposalStatus.Approved && proposal.Status == ProposalStatus.Approved)
        {
            await TryApplyApprovedProposalAsync(proposal, cancellationToken);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return FleetKickCrewResult.Succeeded(proposal.Id, "Kick proposal submitted.");
    }

    /// <summary>Proposes removing a No-Crew member (direct fleet membership) from the fleet.</summary>
    public async Task<FleetKickCrewResult> CreateMemberKickAsync(
        int fleetId,
        int authorUserId,
        int targetUserId,
        string? reason,
        CancellationToken cancellationToken)
    {
        if (authorUserId == targetUserId)
        {
            return FleetKickCrewResult.Failed("You cannot propose kicking yourself. Leave the fleet instead.");
        }

        var fleet = await fleetRepository.GetByIdAsync(fleetId, cancellationToken);
        if (fleet is null)
        {
            return FleetKickCrewResult.Failed("Fleet not found.");
        }

        var authorMembership = await membershipRepository.GetActiveMembershipAsync(authorUserId, cancellationToken);
        if (authorMembership is null)
        {
            return FleetKickCrewResult.Failed("You must be in a fleet crew to propose fleet removals.");
        }

        if (!await fleetRepository.IsCrewInFleetAsync(authorMembership.CrewId, fleetId, cancellationToken))
        {
            return FleetKickCrewResult.Failed("Your crew is not in this fleet.");
        }

        var (canPropose, proposeError) = await ProposalCreationAuthorization.EnsureFleetMemberCanCreateAsync(
            fleet,
            authorMembership,
            authorMembership.Crew,
            giftRepository,
            contentTenureService,
            cancellationToken);
        if (!canPropose)
        {
            return FleetKickCrewResult.Failed(
                proposeError ?? "You are not allowed to create fleet proposals yet.");
        }

        if (await fleetRepository.GetFleetMembershipAsync(targetUserId, fleetId, cancellationToken) is null)
        {
            return FleetKickCrewResult.Failed(
                "Only members without a crew can be kicked individually. Propose kicking their crew instead.");
        }

        var existing = await proposalRepository.GetPendingFleetKickMemberAsync(fleetId, targetUserId, cancellationToken);
        if (existing is not null)
        {
            return FleetKickCrewResult.Failed("A kick proposal for this member is already pending.", existing.ProposalId);
        }

        var targetUser = await userRepository.GetByIdAsync(targetUserId, cancellationToken);
        if (targetUser is null)
        {
            return FleetKickCrewResult.Failed("Member not found.");
        }

        var targetName = UserDisplay.Name(targetUser);
        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        var utcNow = DateTime.UtcNow;
        var proposal = new Proposal
        {
            FleetId = fleetId,
            AuthorUserId = authorUserId,
            Kind = ProposalKind.FleetKickMember,
            CreatedAt = utcNow,
            LastActivityAt = utcNow
        };

        await ProposalVotingService.ApplyTimerRulesOnCreateAsync(
            proposal, utcNow, crewRepository, fleetRepository, cancellationToken);
        await proposalRepository.AddProposalAsync(proposal, cancellationToken);
        await proposalRepository.AddFleetKickCrewAsync(new ProposalFleetKickCrew
        {
            Proposal = proposal,
            TargetUserId = targetUserId,
            Reason = trimmedReason,
            Title = $"Remove {targetName} from the fleet",
            Description = trimmedReason is null
                ? $"Remove {targetName} from this fleet.\nThey will lose fleet chats, posts, and Library of Things access."
                : $"Remove {targetName} from this fleet.\nThey will lose fleet chats, posts, and Library of Things access.\nReason: {trimmedReason}"
        }, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await ProposalVotingService.EnsureAuthorApproveVoteAsync(
            proposalRepository,
            proposal,
            utcNow,
            cancellationToken);
        var statusBefore = proposal.Status;
        await ProposalVotingService.RecalculateAfterAuthorVoteAsync(
            proposal,
            proposalRepository,
            fleetRepository,
            crewRepository,
            utcNow,
            cancellationToken);
        if (statusBefore != ProposalStatus.Approved && proposal.Status == ProposalStatus.Approved)
        {
            await TryApplyApprovedProposalAsync(proposal, cancellationToken);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (proposal.Status == ProposalStatus.Pending)
        {
            var fleetCrews = await fleetRepository.GetFleetCrewsAsync(fleetId, cancellationToken);
            foreach (var fleetCrew in fleetCrews)
            {
                await notificationService.NotifyCrewAsync(
                    fleetCrew.CrewId,
                    NotificationKind.NewFleetProposal,
                    "Fleet removal proposal",
                    $"Vote on removing {targetName} from {fleet.Name}.",
                    ProposalRouting.StatusListUrl(proposal),
                    relatedEntityId: proposal.Id,
                    excludeUserId: authorUserId,
                    cancellationToken: cancellationToken);
            }
        }

        return FleetKickCrewResult.Succeeded(proposal.Id, "Kick proposal submitted.");
    }

    public async Task TryApplyApprovedProposalAsync(Proposal proposal, CancellationToken cancellationToken)
    {
        if (proposal.Kind is not (ProposalKind.FleetKickCrew or ProposalKind.FleetKickMember)
            || proposal.Status != ProposalStatus.Approved)
        {
            return;
        }

        var kick = await proposalRepository.GetFleetKickCrewByProposalIdAsync(proposal.Id, cancellationToken);
        if (kick is null || kick.IsApplied || !proposal.FleetId.HasValue)
        {
            return;
        }

        var fleetId = proposal.FleetId.Value;
        if (kick.TargetUserId is int targetUserId)
        {
            var membership = await fleetRepository.GetFleetMembershipAsync(targetUserId, fleetId, cancellationToken);
            if (membership is not null)
            {
                await contentTenureService.PauseFleetAsync(targetUserId, fleetId, cancellationToken);
                await fleetRepository.RemoveFleetMembershipAsync(membership, cancellationToken);
            }

            kick.IsApplied = true;
            return;
        }

        if (kick.TargetCrewId is not int targetCrewId)
        {
            return;
        }

        var fleetCrew = await fleetRepository.GetFleetCrewAsync(fleetId, targetCrewId, cancellationToken);
        if (fleetCrew is not null)
        {
            await contentTenureService.OnCrewLeftFleetAsync(
                targetCrewId,
                fleetId,
                cancellationToken);
            await fleetRepository.RemoveFleetCrewAsync(fleetCrew, cancellationToken);
        }

        var room = await fleetRepository.GetLinkedFleetChatRoomAsync(
            fleetId,
            targetCrewId,
            cancellationToken);
        if (room is not null)
        {
            room.IsDeleted = true;
            room.LinkedCrewId = null;
        }

        kick.IsApplied = true;
    }
}
