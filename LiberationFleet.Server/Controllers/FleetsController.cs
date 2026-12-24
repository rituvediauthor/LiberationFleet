using LiberationFleet.Server.Application.Features.Crews.Commands.SubmitJoinRequest;
using LiberationFleet.Server.Application.Features.Crews.Contracts;
using LiberationFleet.Server.Application.Features.Fleets.Commands.AcceptFleetRules;
using LiberationFleet.Server.Application.Features.Fleets.Commands.CreateFleet;
using LiberationFleet.Server.Application.Features.Fleets.Commands.CreateFleetForumComment;
using LiberationFleet.Server.Application.Features.Fleets.Commands.CreateFleetForumPost;
using LiberationFleet.Server.Application.Features.Fleets.Commands.CreateFleetRule;
using LiberationFleet.Server.Application.Features.Fleets.Commands.DeleteFleetForumPost;
using LiberationFleet.Server.Application.Features.Fleets.Commands.DeleteFleetRule;
using LiberationFleet.Server.Application.Features.Fleets.Commands.InviteCrewToFleet;
using LiberationFleet.Server.Application.Features.Fleets.Commands.LeaveFleet;
using LiberationFleet.Server.Application.Features.Fleets.Commands.ProposeFleetKickCrew;
using LiberationFleet.Server.Application.Features.Fleets.Commands.ProposeFleetKickMember;
using LiberationFleet.Server.Application.Features.Fleets.Commands.UpdateFleetRule;
using LiberationFleet.Server.Application.Features.Fleets.Commands.RecordFleetGifts;
using LiberationFleet.Server.Application.Features.Fleets.Commands.SubmitFleetJoinRequest;
using LiberationFleet.Server.Application.Features.Fleets.Commands.UpdateFleet;
using LiberationFleet.Server.Application.Features.Fleets.Commands.UpdateFleetForumComment;
using LiberationFleet.Server.Application.Features.Fleets.Commands.UpdateFleetForumPost;
using LiberationFleet.Server.Application.Features.Forums.Commands.ToggleForumCommentLike;
using LiberationFleet.Server.Application.Features.Forums.Commands.ToggleForumPostLike;
using LiberationFleet.Server.Application.Features.Forums.Contracts;
using LiberationFleet.Server.Application.Features.Forums.Events;
using LiberationFleet.Server.Application.Features.Notifications.Contracts;
using LiberationFleet.Server.Application.Features.Forums.Queries.GetForumCommentLikers;
using LiberationFleet.Server.Application.Features.Forums.Queries.GetForumPostLikers;
using LiberationFleet.Server.Application.Features.Fleets.Contracts;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetCurrentFleet;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetChatRooms;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetCrewDetail;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetCrewmateProfile;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetCrews;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetDurableLibraryUnits;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetEmergencies;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetForumCommentReplies;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetForumPostDetail;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetForumPosts;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetGiftLog;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetLibraryStatus;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetLibraryUnitDetail;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetNextAid;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetRule;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetRules;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetReceptionOrder;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetStatus;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetFleetStockLibraryOfferings;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetMyFleetJoinRequests;
using LiberationFleet.Server.Application.Features.Fleets.Queries.GetPublicFleetRules;
using LiberationFleet.Server.Application.Features.Fleets.Queries.LookupCrewByJoinCode;
using LiberationFleet.Server.Application.Features.Fleets.Queries.SearchFleets;
using LiberationFleet.Server.Application.Features.Library;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Filters;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LiberationFleet.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[ServiceFilter(typeof(FleetRuleAcceptanceFilter))]
public class FleetsController : ControllerBase
{
    private readonly IMediator _mediator;

    public FleetsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("status")]
    [SkipFleetRuleAcceptance]
    public async Task<IActionResult> GetStatus()
    {
        var result = await _mediator.Send(new GetFleetStatusQuery());
        return Ok(result);
    }

    [HttpPost("accept-rules")]
    [SkipFleetRuleAcceptance]
    public async Task<IActionResult> AcceptRules([FromBody] AcceptFleetRulesBody body)
    {
        var result = await _mediator.Send(new AcceptFleetRulesCommand(body.AcceptedRuleIds));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("lookup-crew")]
    public async Task<IActionResult> LookupCrew([FromQuery] string joinCode)
    {
        var result = await _mediator.Send(new LookupCrewByJoinCodeQuery(joinCode));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("invite-crew")]
    public async Task<IActionResult> InviteCrew([FromBody] InviteCrewToFleetRequest body)
    {
        var result = await _mediator.Send(new InviteCrewToFleetCommand(body.JoinCode));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateFleetRequest body)
    {
        var result = await _mediator.Send(new CreateFleetCommand(
            body.Name,
            body.Privacy,
            body.Scope,
            body.CountryCode,
            body.AllowedZipCodes));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("search")]
    public async Task<IActionResult> Search([FromBody] SearchFleetsQuery query)
    {
        var result = await _mediator.Send(query);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{fleetId:int}/public-rules")]
    [SkipFleetRuleAcceptance]
    public async Task<IActionResult> GetPublicRules(int fleetId)
    {
        var result = await _mediator.Send(new GetPublicFleetRulesQuery(fleetId, null));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("public-rules")]
    [SkipFleetRuleAcceptance]
    public async Task<IActionResult> GetPublicRulesByJoinCode([FromQuery] string joinCode)
    {
        var result = await _mediator.Send(new GetPublicFleetRulesQuery(null, joinCode));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("join-request")]
    public async Task<IActionResult> SubmitJoinRequest([FromBody] SubmitFleetJoinRequestBody body)
    {
        var result = await _mediator.Send(new SubmitFleetJoinRequestCommand(
            body.FleetId,
            body.JoinCode,
            body.AcceptedRuleIds));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("join-requests/mine")]
    public async Task<IActionResult> GetMyJoinRequests()
    {
        var result = await _mediator.Send(new GetMyFleetJoinRequestsQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current")]
    public async Task<IActionResult> GetCurrent()
    {
        var result = await _mediator.Send(new GetCurrentFleetQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("current")]
    public async Task<IActionResult> UpdateCurrent([FromBody] UpdateFleetRequest body)
    {
        var result = await _mediator.Send(new UpdateFleetCommand(
            body.Name,
            body.Privacy,
            body.Scope,
            body.CountryCode,
            body.AllowedZipCodes,
            body.RequireApprovalForEdits,
            body.DuoVoteTimeoutMode,
            body.AutoResolveOverTime,
            body.BaseAutoResolveHours,
            body.ChangeAutoResolveTimerOnFirstReject,
            body.AutoResolveHoursAfterFirstReject,
            body.LibraryOfThingsEnabled,
            body.AllowCrewmateFileAttachments,
            body.MinimumCrewmateTenureDaysForAttachments,
            body.MinimumContributionForAttachments,
            body.MinimumCrewmateTenureDaysForProposals,
            body.MinimumContributionForProposals,
            body.ImageResourceId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("leave")]
    [SkipFleetRuleAcceptance]
    public async Task<IActionResult> Leave()
    {
        var result = await _mediator.Send(new LeaveFleetCommand());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/crews")]
    public async Task<IActionResult> GetCurrentCrews()
    {
        var result = await _mediator.Send(new GetFleetCrewsQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/crews/{crewId:int}")]
    public async Task<IActionResult> GetCrewDetail(int crewId)
    {
        var result = await _mediator.Send(new GetFleetCrewDetailQuery(crewId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/crewmates/{userId:int}")]
    public async Task<IActionResult> GetCrewmateProfile(int userId)
    {
        var result = await _mediator.Send(new GetFleetCrewmateProfileQuery(userId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("current/crewmates/{userId:int}/kick")]
    public async Task<IActionResult> ProposeKickMember(int userId, [FromBody] ProposeFleetKickCrewBody? body)
    {
        var result = await _mediator.Send(new ProposeFleetKickMemberCommand(userId, body?.Reason));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("current/crews/{crewId:int}/kick")]
    public async Task<IActionResult> ProposeKickCrew(int crewId, [FromBody] ProposeFleetKickCrewBody? body)
    {
        var result = await _mediator.Send(new ProposeFleetKickCrewCommand(crewId, body?.Reason));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("current/crews/{crewId:int}/join")]
    public async Task<IActionResult> JoinCrew(int crewId, [FromBody] SubmitJoinRequestBody? body)
    {
        var result = await _mediator.Send(new SubmitJoinRequestCommand(
            crewId,
            null,
            body?.AcceptedRuleIds ?? Array.Empty<int>()));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/gift-log")]
    public async Task<IActionResult> GetGiftLog(
        [FromQuery] int limit = 50,
        [FromQuery] DateTime? beforeCreatedAt = null,
        [FromQuery] int? beforeId = null)
    {
        var result = await _mediator.Send(new GetFleetGiftLogQuery(limit, beforeCreatedAt, beforeId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/reception-order")]
    public async Task<IActionResult> GetReceptionOrder([FromQuery] int limit = 30)
    {
        var items = await _mediator.Send(new GetFleetReceptionOrderQuery(limit));
        return Ok(new
        {
            success = true,
            message = "Fleet reception order loaded.",
            items
        });
    }

    [HttpPost("current/gifts")]
    [HttpPost("current/gifts/batch")]
    public async Task<IActionResult> RecordGiftsBatch([FromBody] RecordFleetGiftsCommand command)
    {
        var result = await _mediator.Send(command);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/next-aid")]
    public async Task<IActionResult> GetNextAid()
    {
        var nextAid = await _mediator.Send(new GetFleetNextAidQuery());
        return Ok(new
        {
            success = true,
            message = nextAid is null ? "No aid needed right now." : "Next aid loaded.",
            nextAid
        });
    }

    [HttpGet("current/emergencies")]
    public async Task<IActionResult> GetEmergencies()
    {
        var result = await _mediator.Send(new GetFleetEmergenciesQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/chats")]
    public async Task<IActionResult> GetChats()
    {
        var result = await _mediator.Send(new GetFleetChatRoomsQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/rules")]
    public async Task<IActionResult> GetRules()
    {
        var result = await _mediator.Send(new GetFleetRulesQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/rules/{id:int}")]
    public async Task<IActionResult> GetRule(int id)
    {
        var result = await _mediator.Send(new GetFleetRuleQuery(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("current/rules")]
    public async Task<IActionResult> CreateRule([FromBody] WriteFleetRuleRequest body)
    {
        var result = await _mediator.Send(new CreateFleetRuleCommand(body.IsPublic, body.Title, body.Description));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("current/rules/{id:int}")]
    public async Task<IActionResult> UpdateRule(int id, [FromBody] WriteFleetRuleRequest body)
    {
        var result = await _mediator.Send(new UpdateFleetRuleCommand(id, body.IsPublic, body.Title, body.Description));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("current/rules/{id:int}")]
    public async Task<IActionResult> DeleteRule(int id)
    {
        var result = await _mediator.Send(new DeleteFleetRuleCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/library-status")]
    public async Task<IActionResult> GetLibraryStatus()
    {
        var result = await _mediator.Send(new GetFleetLibraryStatusQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/library/durable-units")]
    public async Task<IActionResult> GetLibraryDurableUnits(
        [FromQuery] string? search,
        [FromQuery] int[]? categoryIds,
        [FromQuery] int limit = 30,
        [FromQuery] int offset = 0)
    {
        var result = await _mediator.Send(new GetFleetDurableLibraryUnitsQuery(
            search,
            categoryIds ?? Array.Empty<int>(),
            limit,
            offset));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/library/stock-units")]
    public async Task<IActionResult> GetLibraryStockUnits(
        [FromQuery] string kind,
        [FromQuery] string? search,
        [FromQuery] int[]? categoryIds,
        [FromQuery] int limit = 30,
        [FromQuery] int offset = 0)
    {
        if (!LibraryEnumParser.TryParseOfferingKind(kind, out var offeringKind)
            || offeringKind is not (LibraryOfferingKind.Consumable or LibraryOfferingKind.Service or LibraryOfferingKind.Digital))
        {
            return BadRequest(new
            {
                success = false,
                message = "Kind must be Consumable, Service, or Digital."
            });
        }

        var result = await _mediator.Send(new GetFleetStockLibraryOfferingsQuery(
            offeringKind,
            search,
            categoryIds ?? Array.Empty<int>(),
            limit,
            offset));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/library/units/{unitId:int}")]
    public async Task<IActionResult> GetLibraryUnitDetail(int unitId)
    {
        var result = await _mediator.Send(new GetFleetLibraryUnitDetailQuery(unitId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/forums")]
    public async Task<IActionResult> GetForums([FromQuery] int offset = 0, [FromQuery] int limit = 20)
    {
        var result = await _mediator.Send(new GetFleetForumPostsQuery(offset, limit));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/forums/{id:int}")]
    public async Task<IActionResult> GetForumDetail(int id)
    {
        var result = await _mediator.Send(new GetFleetForumPostDetailQuery(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/forums/{postId:int}/comments/{parentCommentId:int}/replies")]
    public async Task<IActionResult> GetForumCommentReplies(int postId, int parentCommentId)
    {
        var result = await _mediator.Send(new GetFleetForumCommentRepliesQuery(postId, parentCommentId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("current/forums")]
    public async Task<IActionResult> CreateForum([FromBody] CreateFleetForumPostRequest body)
    {
        var result = await _mediator.Send(new CreateFleetForumPostCommand(
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.IsAdultContent,
            body.MentionedUserIds,
            body.NotificationPreview,
            body.EventStartsAt));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("current/forums/{id:int}")]
    public async Task<IActionResult> UpdateForum(int id, [FromBody] UpdateFleetForumPostRequest body)
    {
        var result = await _mediator.Send(new UpdateFleetForumPostCommand(
            id,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.MentionedUserIds,
            body.EventStartsAt));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/forums/events/upcoming")]
    public async Task<IActionResult> GetUpcomingForumEvents()
    {
        var result = await _mediator.Send(new GetUpcomingForumEventsQuery(Fleet: true));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("current/forums/{id:int}/attending")]
    public async Task<IActionResult> SetForumEventAttending(int id, [FromBody] ForumEventAttendanceRequest body)
    {
        var result = await _mediator.Send(new SetForumEventAttendanceCommand(id, body?.Attending ?? false));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/forums/{id:int}/attendees")]
    public async Task<IActionResult> GetForumEventAttendees(int id)
    {
        var result = await _mediator.Send(new GetForumEventAttendeesQuery(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("current/forums/{id:int}/reminder")]
    public async Task<IActionResult> SetForumEventReminder(int id, [FromBody] ForumEventReminderRequest body)
    {
        var result = await _mediator.Send(new SetForumEventReminderCommand(id, body?.MinutesBefore));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("current/forums/{id:int}")]
    public async Task<IActionResult> DeleteForum(int id)
    {
        var result = await _mediator.Send(new DeleteFleetForumPostCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("current/forums/{id:int}/comments")]
    public async Task<IActionResult> CreateForumComment(int id, [FromBody] CreateFleetForumCommentRequest body)
    {
        var result = await _mediator.Send(new CreateFleetForumCommentCommand(
            id,
            body.ParentCommentId,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.MentionedUserIds,
            body.NotificationPreview));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("current/forums/{postId:int}/comments/{commentId:int}")]
    public async Task<IActionResult> UpdateForumComment(int postId, int commentId, [FromBody] UpdateFleetForumCommentRequest body)
    {
        body ??= new UpdateFleetForumCommentRequest();
        var result = await _mediator.Send(new UpdateFleetForumCommentCommand(
            postId,
            commentId,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.MentionedUserIds));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("current/forums/{id:int}/like")]
    public async Task<IActionResult> ToggleForumPostLike(int id, [FromBody] ContentLikeRequest? body)
    {
        var result = await _mediator.Send(new ToggleForumPostLikeCommand(id, body?.NotificationPreview));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("current/forums/{postId:int}/comments/{commentId:int}/like")]
    public async Task<IActionResult> ToggleForumCommentLike(
        int postId,
        int commentId,
        [FromBody] ContentLikeRequest? body)
    {
        var result = await _mediator.Send(new ToggleForumCommentLikeCommand(
            postId,
            commentId,
            body?.NotificationPreview));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/forums/{postId:int}/likers")]
    public async Task<IActionResult> GetForumPostLikers(int postId)
    {
        var result = await _mediator.Send(new GetForumPostLikersQuery(postId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("current/forums/{postId:int}/comments/{commentId:int}/likers")]
    public async Task<IActionResult> GetForumCommentLikers(int postId, int commentId)
    {
        var result = await _mediator.Send(new GetForumCommentLikersQuery(postId, commentId));
        return result.Success ? Ok(result) : BadRequest(result);
    }
}
