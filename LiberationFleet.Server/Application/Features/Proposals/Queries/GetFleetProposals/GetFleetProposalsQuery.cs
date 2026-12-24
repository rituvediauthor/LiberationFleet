using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Chats;
using LiberationFleet.Server.Application.Features.Crews;
using LiberationFleet.Server.Application.Features.Fleets;
using LiberationFleet.Server.Application.Features.Proposals.Contracts;
using LiberationFleet.Server.Application.Features.Rules;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Proposals.Queries.GetFleetProposals;

public record GetFleetProposalsQuery(string Status) : IRequest<ProposalListResponse>;

public class GetFleetProposalsQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
    IFleetRepository fleetRepository,
    ICrewRepository crewRepository,
    IProposalRepository proposalRepository,
    ICryptoRepository cryptoRepository,
    CrewSettingsProposalService crewSettingsProposalService,
    CrewRulesProposalService crewRulesProposalService,
    CrewChatsProposalService crewChatsProposalService,
    CrewmateKickProposalService crewmateKickProposalService,
    CrewmateRejoinProposalService crewmateRejoinProposalService,
    CrewJoinRequestProposalService crewJoinRequestProposalService,
    CrewRoleProposalService crewRoleProposalService,
    ClaimPlaceholderIdentityProposalService claimPlaceholderIdentityProposalService,
    CrewmatePermissionProposalService crewmatePermissionProposalService,
    CrewmateAidStatProposalService crewmateAidStatProposalService,
    CrewApplyToFleetProposalService crewApplyToFleetProposalService,
    CrewLeaveFleetProposalService crewLeaveFleetProposalService,
    CrewStartSeasonProposalService crewStartSeasonProposalService,
    FleetJoinRequestProposalService fleetJoinRequestProposalService,
    FleetKickCrewProposalService fleetKickCrewProposalService,
    FleetSettingsProposalService fleetSettingsProposalService,
    FleetRulesProposalService fleetRulesProposalService,
    IUserBlockRepository blockRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<GetFleetProposalsQuery, ProposalListResponse>
{
    public async Task<ProposalListResponse> Handle(GetFleetProposalsQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new ProposalListResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var membership = await membershipRepository.GetActiveMembershipAsync(userId, cancellationToken);
        if (membership is null)
        {
            return new ProposalListResponse { Success = false, Message = "You are not in a crew." };
        }

        var fleet = await fleetRepository.GetFleetForCrewAsync(membership.CrewId, cancellationToken);
        if (fleet is null)
        {
            return new ProposalListResponse { Success = false, Message = "Your crew is not in a fleet." };
        }

        var status = ProposalMapper.ParseStatus(request.Status);
        var utcNow = DateTime.UtcNow;
        var pending = await proposalRepository.GetByFleetAndStatusAsync(
            fleet.Id,
            ProposalStatus.Pending,
            cancellationToken);

        await ProposalListTimer.ResolveExpiredAsync(
            pending,
            utcNow,
            crewRepository,
            fleetRepository,
            proposalRepository,
            (proposal, statusBefore, ct) => ProposalApprovalCoordinator.ProcessNewlyApprovedAsync(
                proposal,
                statusBefore,
                crewSettingsProposalService,
                crewRulesProposalService,
                crewChatsProposalService,
                crewmateKickProposalService,
                crewmateRejoinProposalService,
                crewJoinRequestProposalService,
                crewRoleProposalService,
                claimPlaceholderIdentityProposalService,
                crewmatePermissionProposalService,
                crewmateAidStatProposalService,
                crewApplyToFleetProposalService,
                crewLeaveFleetProposalService,
                crewStartSeasonProposalService,
                fleetJoinRequestProposalService,
                fleetKickCrewProposalService,
                fleetSettingsProposalService,
                fleetRulesProposalService,
                ct),
            cancellationToken,
            persistResolvedStatus: ct => ProposalReadPersistence.TrySaveAsync(unitOfWork, ct));

        await ProposalReadPersistence.TrySaveAsync(unitOfWork, cancellationToken);

        IReadOnlyList<Proposal> storedRequested = status == ProposalStatus.Pending
            ? pending
            : await proposalRepository.GetByFleetAndStatusAsync(fleet.Id, status, cancellationToken);
        var proposals = ProposalListTimer.SelectForRequestedStatus(status, pending, storedRequested);

        var hiddenUserIds = await blockRepository.GetHiddenUserIdsForViewerAsync(userId, cancellationToken);
        proposals = proposals
            .Where(p => ProposalMapper.IsVisibleDespiteBlock(p.Kind) || !hiddenUserIds.Contains(p.AuthorUserId))
            .ToList();

        var fleetSettingChanges = await proposalRepository.GetFleetSettingChangesByProposalIdsAsync(
            proposals.Where(p => p.Kind == ProposalKind.FleetSettingChange).Select(p => p.Id),
            cancellationToken);
        var fleetJoinRequests = await proposalRepository.GetFleetJoinRequestsByProposalIdsAsync(
            proposals.Where(p => p.Kind == ProposalKind.FleetJoinRequest).Select(p => p.Id),
            cancellationToken);
        var fleetKickCrews = await proposalRepository.GetFleetKickCrewsByProposalIdsAsync(
            proposals.Where(p => p.Kind is ProposalKind.FleetKickCrew or ProposalKind.FleetKickMember).Select(p => p.Id),
            cancellationToken);
        var fleetRuleChanges = await proposalRepository.GetFleetRuleChangesByProposalIdsAsync(
            proposals.Where(p => p.Kind == ProposalKind.FleetRuleChange).Select(p => p.Id),
            cancellationToken);
        var fleetChatChanges = await proposalRepository.GetCrewChatChangesByProposalIdsAsync(
            proposals.Where(p => p.Kind == ProposalKind.FleetChatChange).Select(p => p.Id),
            cancellationToken);
        var fleetNotices = await proposalRepository.GetFleetNoticesByProposalIdsAsync(
            proposals.Where(p => p.Kind == ProposalKind.General).Select(p => p.Id),
            cancellationToken);

        var generalResourceIds = proposals
            .Where(p => p.Kind == ProposalKind.General)
            .Select(p => p.Id.ToString())
            .ToList();
        var envelopes = await cryptoRepository.GetEnvelopesAsync(
            EncryptedContentType.Proposal,
            generalResourceIds,
            fleetId: fleet.Id,
            cancellationToken: cancellationToken);
        var envelopeById = ProposalMapper.IndexByResourceId(envelopes);
        var votesByProposalId = await proposalRepository.GetVotesForUserByProposalIdsAsync(
            proposals.Select(p => p.Id),
            userId,
            cancellationToken);

        var items = new List<ProposalListItemDto>();
        foreach (var proposal in proposals)
        {
            fleetSettingChanges.TryGetValue(proposal.Id, out var fleetSettingChange);
            fleetJoinRequests.TryGetValue(proposal.Id, out var fleetJoinRequest);
            fleetKickCrews.TryGetValue(proposal.Id, out var fleetKickCrew);
            fleetRuleChanges.TryGetValue(proposal.Id, out var fleetRuleChange);
            fleetChatChanges.TryGetValue(proposal.Id, out var fleetChatChange);
            fleetNotices.TryGetValue(proposal.Id, out var fleetNotice);
            EncryptedContentEnvelope? envelope = null;
            if (proposal.Kind == ProposalKind.General)
            {
                envelopeById.TryGetValue(proposal.Id.ToString(), out envelope);
            }
            votesByProposalId.TryGetValue(proposal.Id, out var vote);
            var currentUserVote = vote is null ? null : vote.IsApprove ? "approve" : "disapprove";
            items.Add(ProposalMapper.MapListItem(
                proposal,
                envelope,
                currentUserVote: currentUserVote,
                crewChatChange: fleetChatChange,
                fleetRuleChange: fleetRuleChange,
                fleetSettingChange: fleetSettingChange,
                fleetJoinRequest: fleetJoinRequest,
                fleetKickCrew: fleetKickCrew,
                fleetNotice: envelope is null ? fleetNotice : null));
        }

        return new ProposalListResponse
        {
            Success = true,
            Message = "Fleet proposals loaded.",
            Items = items
        };
    }
}
