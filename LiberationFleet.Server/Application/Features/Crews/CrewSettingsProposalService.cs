using LiberationFleet.Server.Application.Common;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Crews.Commands.UpdateCrew;
using LiberationFleet.Server.Application.Features.Notifications;
using LiberationFleet.Server.Application.Features.Proposals;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Entities;
using LiberationFleet.Server.Domain.Enums;

namespace LiberationFleet.Server.Application.Features.Crews;

public class CrewSettingsProposalService(
    IProposalRepository proposalRepository,
    ICrewRepository crewRepository,
    IFleetRepository fleetRepository,
    NotificationService notificationService,
    CrewInNeedReevaluationService crewInNeedReevaluationService,
    IUnitOfWork unitOfWork)
{
    public async Task<int> CreateProposalsAsync(
        Crew crew,
        int authorUserId,
        IReadOnlyList<CrewSettingChangeItem> changes,
        CancellationToken cancellationToken)
    {
        var utcNow = DateTime.UtcNow;
        var created = 0;

        foreach (var change in changes)
        {
            var proposal = new Proposal
            {
                CrewId = crew.Id,
                AuthorUserId = authorUserId,
                Kind = ProposalKind.CrewSettingChange,
                CreatedAt = utcNow,
                LastActivityAt = utcNow
            };

            ProposalVotingService.ApplyTimerRulesOnCreate(
                proposal,
                utcNow,
                ProposalAutoResolveSettings.From(crew));
            await proposalRepository.AddProposalAsync(proposal, cancellationToken);
            var description = CrewSettingsChangeDescriber.BuildDescription(change);
            await proposalRepository.AddCrewSettingChangeAsync(new ProposalCrewSettingChange
            {
                Proposal = proposal,
                Field = change.Field,
                NewValue = change.NewValue,
                Title = CrewSettingsChangeDescriber.BuildTitle(change),
                Description = description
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

            await notificationService.NotifyCrewAsync(
                crew.Id,
                NotificationKind.NewProposal,
                "New proposal",
                NotificationPreview.BodyOrFallback(description, "A crew setting change was proposed."),
            ProposalRouting.StatusListUrl(proposal),
            relatedEntityId: proposal.Id,
            excludeUserId: authorUserId,
            cancellationToken: cancellationToken);
            created++;
        }

        return created;
    }

    public async Task TryApplyApprovedProposalAsync(Proposal proposal, CancellationToken cancellationToken)
    {
        if (proposal.Kind != ProposalKind.CrewSettingChange || proposal.Status != ProposalStatus.Approved)
        {
            return;
        }

        var change = await proposalRepository.GetCrewSettingChangeByProposalIdAsync(proposal.Id, cancellationToken);
        if (change is null || change.IsApplied)
        {
            return;
        }

        var crew = await crewRepository.GetByIdAsync(proposal.CrewId!.Value, cancellationToken);
        if (crew is null)
        {
            return;
        }

        await ApplyChangeAsync(crew, change, cancellationToken);
        change.IsApplied = true;
        if (change.Field == CrewSettingField.ImageResourceId)
        {
            crew.ImageSetByUserId = crew.ImageResourceId is null ? null : proposal.AuthorUserId;
        }

        if (change.Field == CrewSettingField.InNeedDefaultThreshold)
        {
            await crewInNeedReevaluationService.ReevaluateCrewAsync(crew.Id, cancellationToken);
        }

        await notificationService.NotifyCrewAsync(
            proposal.CrewId!.Value,
            NotificationKind.CrewSettingChanged,
            "Crew setting changed",
            NotificationPreview.BodyOrFallback(change.Description, "A crew setting was updated via approved proposal."),
            "/app/crew/edit",
            cancellationToken: cancellationToken);
    }

    public static void ApplyDirectUpdate(
        Crew crew,
        UpdateCrewCommand request,
        CrewPrivacy privacy,
        CrewScope scope)
    {
        crew.Name = request.Name.Trim();
        crew.MaxSize = request.MaxSize;
        crew.Privacy = privacy;
        crew.Scope = scope;
        if (scope == CrewScope.Local)
        {
            crew.CountryCode = CountryCodes.Normalize(request.CountryCode);
            AllowedZipCodeSync.SetCrewZips(crew, request.AllowedZipCodes);
        }
        else
        {
            crew.CountryCode = null;
            AllowedZipCodeSync.SetCrewZips(crew, Array.Empty<string>());
        }
        crew.AllowSurvivalThresholds = request.AllowSurvivalThresholds;
        crew.SurvivalThresholdContributionPercent = request.SurvivalThresholdContributionPercent;
        crew.RequireApprovalForEdits = request.RequireApprovalForEdits;
        crew.DuoVoteTimeoutMode = Enum.TryParse<DuoVoteTimeoutMode>(request.DuoVoteTimeoutMode, true, out var duo)
            && Enum.IsDefined(duo)
            ? duo
            : DuoVoteTimeoutMode.AutoReject;
        crew.AutoResolveOverTime = request.AutoResolveOverTime;
        crew.BaseAutoResolveHours = request.BaseAutoResolveHours;
        crew.ChangeAutoResolveTimerOnFirstReject = request.ChangeAutoResolveTimerOnFirstReject;
        crew.AutoResolveHoursAfterFirstReject = request.AutoResolveHoursAfterFirstReject;
        crew.InNeedDefaultThreshold = request.InNeedDefaultThreshold;
        crew.FinancialMembershipContributionFloor = request.FinancialMembershipContributionFloor;
        crew.LibraryOfThingsEnabled = request.LibraryOfThingsEnabled;
        crew.MemberCycleCapMode = CrewUpdateValidator.ParseCycleCapMode(request.MemberCycleCapMode);
        crew.MemberCycleCapFixedAmount = request.MemberCycleCapFixedAmount;
        crew.MemberCycleCapMultiplier = request.MemberCycleCapMultiplier;
        crew.NonMemberCycleCapMode = CrewUpdateValidator.ParseCycleCapMode(request.NonMemberCycleCapMode);
        crew.NonMemberCycleCapFixedAmount = request.NonMemberCycleCapFixedAmount;
        crew.NonMemberCycleCapMultiplier = request.NonMemberCycleCapMultiplier;
        crew.AllowCrewmateFileAttachments = request.AllowCrewmateFileAttachments;
        crew.MinimumCrewmateTenureDaysForAttachments = request.MinimumCrewmateTenureDaysForAttachments;
        crew.MinimumContributionForAttachments = request.MinimumContributionForAttachments;
        crew.MinimumCrewmateTenureDaysForProposals = request.MinimumCrewmateTenureDaysForProposals;
        crew.MinimumContributionForProposals = request.MinimumContributionForProposals;
        crew.AllowCrossCrewGiving = request.AllowCrossCrewGiving;
        crew.ImageResourceId = string.IsNullOrWhiteSpace(request.ImageResourceId)
            ? null
            : request.ImageResourceId.Trim();
    }

    private async Task ApplyChangeAsync(Crew crew, ProposalCrewSettingChange change, CancellationToken cancellationToken)
    {
        switch (change.Field)
        {
            case CrewSettingField.Name:
                crew.Name = change.NewValue;
                break;
            case CrewSettingField.MaxSize:
                var requestedSize = int.Parse(change.NewValue);
                var memberCount = await crewRepository.CountMembersAsync(crew.Id, cancellationToken);
                crew.MaxSize = Math.Max(requestedSize, memberCount);
                break;
            case CrewSettingField.Privacy:
                crew.Privacy = Enum.Parse<CrewPrivacy>(change.NewValue, ignoreCase: true);
                break;
            case CrewSettingField.Scope:
                var scope = Enum.Parse<CrewScope>(change.NewValue, ignoreCase: true);
                crew.Scope = scope;
                if (scope == CrewScope.Online)
                {
                    crew.CountryCode = null;
                    AllowedZipCodeSync.SetCrewZips(crew, Array.Empty<string>());
                }
                break;
            case CrewSettingField.CountryCode:
                crew.CountryCode = string.IsNullOrWhiteSpace(change.NewValue)
                    ? null
                    : CountryCodes.Normalize(change.NewValue);
                break;
            case CrewSettingField.AllowedZipCodes:
                // Legacy ZipCode proposals (enum value 4) stored a single zip; Deserialize handles that.
                AllowedZipCodeSync.SetCrewZips(crew, ZipCodeList.Deserialize(change.NewValue));
                break;
            case CrewSettingField.RadiusMiles:
                // Legacy field; no longer applied.
                break;
            case CrewSettingField.AllowSurvivalThresholds:
                crew.AllowSurvivalThresholds = bool.Parse(change.NewValue);
                break;
            case CrewSettingField.SurvivalThresholdContributionPercent:
                crew.SurvivalThresholdContributionPercent = int.Parse(change.NewValue);
                break;
            case CrewSettingField.RequireApprovalForEdits:
                crew.RequireApprovalForEdits = bool.Parse(change.NewValue);
                break;
            case CrewSettingField.DuoVoteTimeoutMode:
                crew.DuoVoteTimeoutMode = Enum.Parse<DuoVoteTimeoutMode>(change.NewValue);
                break;
            case CrewSettingField.AutoResolveOverTime:
                crew.AutoResolveOverTime = bool.Parse(change.NewValue);
                break;
            case CrewSettingField.BaseAutoResolveHours:
                crew.BaseAutoResolveHours = int.Parse(change.NewValue);
                break;
            case CrewSettingField.ChangeAutoResolveTimerOnFirstReject:
                crew.ChangeAutoResolveTimerOnFirstReject = bool.Parse(change.NewValue);
                break;
            case CrewSettingField.AutoResolveHoursAfterFirstReject:
                crew.AutoResolveHoursAfterFirstReject = int.Parse(change.NewValue);
                break;
            case CrewSettingField.InNeedDefaultThreshold:
                crew.InNeedDefaultThreshold = decimal.Parse(change.NewValue);
                break;
            case CrewSettingField.FinancialMembershipContributionFloor:
                crew.FinancialMembershipContributionFloor = decimal.Parse(change.NewValue);
                break;
            case CrewSettingField.LibraryOfThingsEnabled:
                crew.LibraryOfThingsEnabled = bool.Parse(change.NewValue);
                break;
            case CrewSettingField.MemberCycleCapMode:
                crew.MemberCycleCapMode = Enum.Parse<CycleCapMode>(change.NewValue, ignoreCase: true);
                break;
            case CrewSettingField.MemberCycleCapFixedAmount:
                crew.MemberCycleCapFixedAmount = decimal.Parse(change.NewValue);
                break;
            case CrewSettingField.MemberCycleCapMultiplier:
                crew.MemberCycleCapMultiplier = decimal.Parse(change.NewValue);
                break;
            case CrewSettingField.NonMemberCycleCapMode:
                crew.NonMemberCycleCapMode = Enum.Parse<CycleCapMode>(change.NewValue, ignoreCase: true);
                break;
            case CrewSettingField.NonMemberCycleCapFixedAmount:
                crew.NonMemberCycleCapFixedAmount = decimal.Parse(change.NewValue);
                break;
            case CrewSettingField.NonMemberCycleCapMultiplier:
                crew.NonMemberCycleCapMultiplier = decimal.Parse(change.NewValue);
                break;
            case CrewSettingField.AllowCrewmateFileAttachments:
                crew.AllowCrewmateFileAttachments = bool.Parse(change.NewValue);
                break;
            case CrewSettingField.MinimumCrewmateTenureDaysForAttachments:
                crew.MinimumCrewmateTenureDaysForAttachments = int.Parse(change.NewValue);
                break;
            case CrewSettingField.MinimumContributionForAttachments:
                crew.MinimumContributionForAttachments = decimal.Parse(change.NewValue);
                break;
            case CrewSettingField.MinimumCrewmateTenureDaysForProposals:
                crew.MinimumCrewmateTenureDaysForProposals = int.Parse(change.NewValue);
                break;
            case CrewSettingField.MinimumContributionForProposals:
                crew.MinimumContributionForProposals = decimal.Parse(change.NewValue);
                break;
            case CrewSettingField.AllowCrossCrewGiving:
                crew.AllowCrossCrewGiving = bool.Parse(change.NewValue);
                break;
            case CrewSettingField.ImageResourceId:
                crew.ImageResourceId = string.IsNullOrEmpty(change.NewValue) ? null : change.NewValue;
                break;
        }
    }
}
