using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crews;
using LiberationFleet.Server.Application.Features.Chats;
using LiberationFleet.Server.Application.Features.Fleets;
using LiberationFleet.Server.Application.Features.Rules;
using LiberationFleet.Server.Application.Features.Proposals.Contracts;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Proposals.Queries.GetProposalDetail;

public record GetProposalDetailQuery(int ProposalId) : IRequest<ProposalDetailResponse>;

public class GetProposalDetailQueryHandler(
    ICurrentUserService currentUser,
    ICrewMembershipRepository membershipRepository,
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
    ProposalAnonymousAliasService aliasService,
    IUserBlockRepository blockRepository,
    IFleetRepository fleetRepository,
    ICrewRepository crewRepository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<GetProposalDetailQuery, ProposalDetailResponse>
{
    public async Task<ProposalDetailResponse> Handle(GetProposalDetailQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return new ProposalDetailResponse { Success = false, Message = "Unauthorized." };
        }

        var userId = currentUser.UserId.Value;
        var proposal = await proposalRepository.GetByIdWithAuthorAsync(request.ProposalId, cancellationToken);
        if (proposal is null)
        {
            return new ProposalDetailResponse { Success = false, Message = "Proposal not found." };
        }

        var (allowed, accessError) = await ProposalEligibility.CanUserAccessProposalAsync(
            userId,
            proposal,
            membershipRepository,
            fleetRepository,
            cancellationToken);
        if (!allowed)
        {
            return new ProposalDetailResponse { Success = false, Message = accessError ?? "Access denied." };
        }

        var hiddenUserIds = await blockRepository.GetHiddenUserIdsForViewerAsync(userId, cancellationToken);
        if (!ProposalMapper.IsVisibleDespiteBlock(proposal.Kind) && hiddenUserIds.Contains(proposal.AuthorUserId))
        {
            return new ProposalDetailResponse { Success = false, Message = "Proposal not found." };
        }

        var utcNow = DateTime.UtcNow;
        var statusBefore = proposal.Status;
        var eligible = await ProposalEligibility.GetEligibleVoterCountAsync(
            proposal, proposalRepository, fleetRepository, cancellationToken);
        var duoMode = await ProposalEligibility.GetDuoVoteTimeoutModeAsync(
            proposal, crewRepository, fleetRepository, cancellationToken);
        var autoResolveSettings = await ProposalEligibility.GetAutoResolveSettingsAsync(
            proposal, crewRepository, fleetRepository, cancellationToken);
        ProposalVotingService.TryResolveOnTimer(
            proposal, utcNow, duoMode, autoResolveSettings, eligible);
        if (proposal.Status != statusBefore)
        {
            await ProposalReadPersistence.TrySaveAsync(unitOfWork, cancellationToken);
        }

        await ProposalApprovalCoordinator.ProcessNewlyApprovedAsync(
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
            cancellationToken);
        await ProposalReadPersistence.TrySaveAsync(unitOfWork, cancellationToken);

        EncryptedContentEnvelope? proposalEnvelope = null;
        if (proposal.Kind == ProposalKind.General)
        {
            proposalEnvelope = await cryptoRepository.GetEnvelopeAsync(
                EncryptedContentType.Proposal,
                proposal.Id.ToString(),
                cancellationToken);
        }

        var crewSettingChange = proposal.Kind == ProposalKind.CrewSettingChange
            ? await proposalRepository.GetCrewSettingChangeByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewRuleChange = proposal.Kind == ProposalKind.CrewRuleChange
            ? await proposalRepository.GetCrewRuleChangeByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewChatChange = proposal.Kind is ProposalKind.CrewChatChange or ProposalKind.FleetChatChange
            ? await proposalRepository.GetCrewChatChangeByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewmateKick = proposal.Kind is ProposalKind.CrewmateKick or ProposalKind.CrewmateSeasonKick
            ? await proposalRepository.GetCrewmateKickByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewmateRejoin = proposal.Kind == ProposalKind.CrewmateRejoin
            ? await proposalRepository.GetCrewmateRejoinByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewJoinRequest = proposal.Kind == ProposalKind.CrewJoinRequest
            ? await proposalRepository.GetCrewJoinRequestByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewRoleChange = proposal.Kind == ProposalKind.CrewRoleChange
            ? await proposalRepository.GetCrewRoleChangeByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var claimPlaceholderIdentity = proposal.Kind == ProposalKind.ClaimPlaceholderIdentity
            ? await proposalRepository.GetClaimPlaceholderIdentityByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewmatePermissionGrant = proposal.Kind == ProposalKind.CrewmatePermissionGrant
            ? await proposalRepository.GetCrewmatePermissionGrantByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewmateAidStatChange = proposal.Kind == ProposalKind.CrewmateAidStatChange
            ? await proposalRepository.GetCrewmateAidStatChangeByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var fleetRuleChange = proposal.Kind == ProposalKind.FleetRuleChange
            ? await proposalRepository.GetFleetRuleChangeByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var fleetSettingChange = proposal.Kind == ProposalKind.FleetSettingChange
            ? await proposalRepository.GetFleetSettingChangeByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var fleetJoinRequest = proposal.Kind == ProposalKind.FleetJoinRequest
            ? await proposalRepository.GetFleetJoinRequestByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var fleetKickCrew = proposal.Kind is ProposalKind.FleetKickCrew or ProposalKind.FleetKickMember
            ? await proposalRepository.GetFleetKickCrewByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewApplyToFleet = proposal.Kind == ProposalKind.CrewApplyToFleet
            ? await proposalRepository.GetCrewApplyToFleetByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewLeaveFleet = proposal.Kind == ProposalKind.CrewLeaveFleet
            ? await proposalRepository.GetCrewLeaveFleetByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var crewStartSeason = proposal.Kind == ProposalKind.CrewStartSeason
            ? await proposalRepository.GetCrewStartSeasonByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var fleetNotice = proposal.Kind == ProposalKind.General && proposal.FleetId.HasValue && proposalEnvelope is null
            ? await proposalRepository.GetFleetNoticeByProposalIdAsync(proposal.Id, cancellationToken)
            : null;

        var comments = await proposalRepository.GetCommentsByProposalIdAsync(proposal.Id, cancellationToken);
        var visibleComments = comments
            .Where(c => !hiddenUserIds.Contains(c.AuthorUserId))
            .ToList();
        var topLevel = visibleComments.Where(c => !c.ParentCommentId.HasValue).ToList();
        var usesAnonymousComments = true;
        IReadOnlyDictionary<string, EncryptedContentEnvelope> commentEnvelopeById =
            new Dictionary<string, EncryptedContentEnvelope>(StringComparer.Ordinal);

        if (proposal.FleetId.HasValue)
        {
            var commentIds = visibleComments.Select(c => c.Id.ToString()).ToList();
            var commentEnvelopes = await cryptoRepository.GetEnvelopesAsync(
                EncryptedContentType.ProposalComment,
                commentIds,
                fleetId: proposal.FleetId.Value,
                cancellationToken: cancellationToken);
            commentEnvelopeById = ProposalMapper.IndexByResourceId(commentEnvelopes);
        }
        else if (proposal.CrewId.HasValue)
        {
            var commentIds = visibleComments.Select(c => c.Id.ToString()).ToList();
            var commentEnvelopes = await cryptoRepository.GetEnvelopesAsync(
                EncryptedContentType.ProposalComment,
                commentIds,
                crewId: proposal.CrewId.Value,
                cancellationToken: cancellationToken);
            commentEnvelopeById = ProposalMapper.IndexByResourceId(commentEnvelopes);
        }
        string? viewerAlias = null;
        var aliasRerollsRemaining = 0;
        IReadOnlyDictionary<int, string> nicknameByUserId = new Dictionary<int, string>();

        if (usesAnonymousComments)
        {
            var viewerAliasEntity = await aliasService.GetOrCreateAsync(proposal.Id, userId, cancellationToken);
            viewerAlias = viewerAliasEntity.Nickname;
            aliasRerollsRemaining = viewerAliasEntity.RerollsRemaining;

            var authorIds = visibleComments.Select(c => c.AuthorUserId).Distinct().ToList();
            var nicknameMap = new Dictionary<int, string>(
                await aliasService.GetNicknameMapAsync(proposal.Id, authorIds, cancellationToken))
            {
                [userId] = viewerAlias
            };

            foreach (var authorId in authorIds.Where(id => !nicknameMap.ContainsKey(id)))
            {
                var created = await aliasService.GetOrCreateAsync(proposal.Id, authorId, cancellationToken);
                nicknameMap[created.UserId] = created.Nickname;
            }

            nicknameByUserId = nicknameMap;
            await ProposalReadPersistence.TrySaveAsync(unitOfWork, cancellationToken);
        }

        var displayNameUserIds = new List<int>();
        if (crewmateAidStatChange is not null) displayNameUserIds.Add(crewmateAidStatChange.TargetUserId);
        if (crewRoleChange is not null) displayNameUserIds.Add(crewRoleChange.TargetUserId);
        if (crewmatePermissionGrant is not null) displayNameUserIds.Add(crewmatePermissionGrant.TargetUserId);
        if (crewJoinRequest is not null) displayNameUserIds.Add(crewJoinRequest.ApplicantUserId);
        if (crewmateRejoin is not null) displayNameUserIds.Add(crewmateRejoin.TargetUserId);
        if (crewmateKick is not null) displayNameUserIds.Add(crewmateKick.TargetUserId);
        if (claimPlaceholderIdentity is not null) displayNameUserIds.Add(claimPlaceholderIdentity.PlaceholderUserId);
        if (displayNameUserIds.Count > 0)
        {
            var displayNames = await userRepository.GetDisplayNamesAsync(displayNameUserIds, cancellationToken);
            ProposalMapper.RefreshTargetDisplayNames(
                displayNames,
                crewmateAidStatChange,
                crewRoleChange,
                crewmatePermissionGrant,
                crewJoinRequest,
                crewmateRejoin,
                crewmateKick,
                claimPlaceholderIdentity);
        }

        var commentDtos = topLevel.Select(comment =>
        {
            commentEnvelopeById.TryGetValue(comment.Id.ToString(), out var envelope);
            var replyCount = visibleComments.Count(c => c.ParentCommentId == comment.Id);
            return ProposalMapper.MapComment(
                comment,
                envelope,
                replyCount,
                userId,
                usesAnonymousComments,
                nicknameByUserId);
        }).ToList();

        var vote = await proposalRepository.GetVoteAsync(proposal.Id, userId, cancellationToken);
        var currentUserVote = vote is null ? null : vote.IsApprove ? "approve" : "disapprove";

        var detail = ProposalMapper.MapDetail(
            proposal,
            proposalEnvelope,
            commentDtos,
            userId,
            crewSettingChange,
            crewRuleChange,
            crewChatChange,
            crewmateKick,
            crewmateRejoin,
            crewJoinRequest,
            crewRoleChange,
            claimPlaceholderIdentity,
            crewmatePermissionGrant,
            crewmateAidStatChange,
            currentUserVote,
            viewerAlias,
            aliasRerollsRemaining,
            fleetRuleChange,
            fleetSettingChange,
            fleetJoinRequest,
            fleetKickCrew,
            crewApplyToFleet,
            crewLeaveFleet,
            crewStartSeason,
            fleetNotice);

        if (!proposal.FleetId.HasValue)
        {
            var votesInCrewProposals = await proposalRepository.UserVotesInCrewProposalsAsync(
                userId,
                cancellationToken) != false;
            ProposalMapper.ApplyCrewVoteEligibility(detail, votesInCrewProposals);
        }

        return new ProposalDetailResponse
        {
            Success = true,
            Message = "Proposal loaded.",
            Proposal = detail
        };
    }
}
