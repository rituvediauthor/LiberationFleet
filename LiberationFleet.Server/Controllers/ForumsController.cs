using LiberationFleet.Server.Application.Features.Forums.Events;
using LiberationFleet.Server.Application.Features.Forums.Commands.CreateForumComment;
using LiberationFleet.Server.Application.Features.Forums.Commands.CreateForumPost;
using LiberationFleet.Server.Application.Features.Forums.Commands.DeleteForumPost;
using LiberationFleet.Server.Application.Features.Forums.Commands.ToggleForumCommentLike;
using LiberationFleet.Server.Application.Features.Forums.Commands.ToggleForumPostLike;
using LiberationFleet.Server.Application.Features.Forums.Commands.UpdateForumComment;
using LiberationFleet.Server.Application.Features.Forums.Commands.UpdateForumPost;
using LiberationFleet.Server.Application.Features.Forums.Contracts;
using LiberationFleet.Server.Application.Features.Forums.Queries.GetCrewForumPosts;
using LiberationFleet.Server.Application.Features.Forums.Queries.GetForumCommentLikers;
using LiberationFleet.Server.Application.Features.Forums.Queries.GetForumCommentReplies;
using LiberationFleet.Server.Application.Features.Forums.Queries.GetForumPostDetail;
using LiberationFleet.Server.Application.Features.Forums.Queries.GetForumPostLikers;
using LiberationFleet.Server.Application.Features.Notifications.Contracts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LiberationFleet.Server.Controllers;

[ApiController]
[Route("api/forums")]
[Authorize]
public class ForumsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ForumsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> GetList([FromQuery] int offset = 0, [FromQuery] int limit = 20)
    {
        var result = await _mediator.Send(new GetCrewForumPostsQuery(offset, limit));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetDetail(int id)
    {
        var result = await _mediator.Send(new GetForumPostDetailQuery(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{postId:int}/comments/{parentCommentId:int}/replies")]
    public async Task<IActionResult> GetCommentReplies(int postId, int parentCommentId)
    {
        var result = await _mediator.Send(new GetForumCommentRepliesQuery(postId, parentCommentId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateForumPostRequest body)
    {
        var result = await _mediator.Send(new CreateForumPostCommand(
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.IsAdultContent,
            body.MentionedUserIds,
            body.NotificationPreview,
            body.EventStartsAt));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateForumPostRequest body)
    {
        var result = await _mediator.Send(new UpdateForumPostCommand(
            id,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.MentionedUserIds,
            body.EventStartsAt));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("events/upcoming")]
    public async Task<IActionResult> GetUpcomingEvents()
    {
        var result = await _mediator.Send(new GetUpcomingForumEventsQuery(Fleet: false));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("{id:int}/attending")]
    public async Task<IActionResult> SetAttending(int id, [FromBody] ForumEventAttendanceRequest body)
    {
        var result = await _mediator.Send(new SetForumEventAttendanceCommand(id, body?.Attending ?? false));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{id:int}/attendees")]
    public async Task<IActionResult> GetAttendees(int id)
    {
        var result = await _mediator.Send(new GetForumEventAttendeesQuery(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("{id:int}/reminder")]
    public async Task<IActionResult> SetReminder(int id, [FromBody] ForumEventReminderRequest body)
    {
        var result = await _mediator.Send(new SetForumEventReminderCommand(id, body?.MinutesBefore));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _mediator.Send(new DeleteForumPostCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("{id:int}/comments")]
    public async Task<IActionResult> CreateComment(int id, [FromBody] CreateForumCommentRequest body)
    {
        var result = await _mediator.Send(new CreateForumCommentCommand(
            id,
            body.ParentCommentId,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.MentionedUserIds,
            body.NotificationPreview));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("{postId:int}/comments/{commentId:int}")]
    public async Task<IActionResult> UpdateComment(int postId, int commentId, [FromBody] UpdateForumCommentRequest body)
    {
        body ??= new UpdateForumCommentRequest();
        var result = await _mediator.Send(new UpdateForumCommentCommand(
            postId,
            commentId,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.MentionedUserIds));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("{id:int}/like")]
    public async Task<IActionResult> TogglePostLike(int id, [FromBody] ContentLikeRequest? body)
    {
        var result = await _mediator.Send(new ToggleForumPostLikeCommand(id, body?.NotificationPreview));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("{postId:int}/comments/{commentId:int}/like")]
    public async Task<IActionResult> ToggleCommentLike(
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

    [HttpGet("{postId:int}/likers")]
    public async Task<IActionResult> GetPostLikers(int postId)
    {
        var result = await _mediator.Send(new GetForumPostLikersQuery(postId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{postId:int}/comments/{commentId:int}/likers")]
    public async Task<IActionResult> GetCommentLikers(int postId, int commentId)
    {
        var result = await _mediator.Send(new GetForumCommentLikersQuery(postId, commentId));
        return result.Success ? Ok(result) : BadRequest(result);
    }
}
