using LiberationFleet.Server.Application.Features.Library;
using LiberationFleet.Server.Application.Features.Library.Commands.CancelLibraryRequest;
using LiberationFleet.Server.Application.Features.Library.Commands.CompleteLibraryRequest;
using LiberationFleet.Server.Application.Features.Library.Commands.CreateLibraryOffering;
using LiberationFleet.Server.Application.Features.Library.Commands.CreateLibraryRequest;
using LiberationFleet.Server.Application.Features.Library.Commands.DismissDeniedLibraryRequests;
using LiberationFleet.Server.Application.Features.Library.Commands.DenyLibraryRequest;
using LiberationFleet.Server.Application.Features.Library.Commands.ConfirmLibraryUnitBroken;
using LiberationFleet.Server.Application.Features.Library.Commands.RecordLibraryMaintenance;
using LiberationFleet.Server.Application.Features.Library.Commands.ReportLibraryUnitBroken;
using LiberationFleet.Server.Application.Features.Library.Commands.RecordLibraryAcquisition;
using LiberationFleet.Server.Application.Features.Library.Commands.ReportLibraryUnitFixed;
using LiberationFleet.Server.Application.Features.Library.Commands.SendLibraryRequestMessage;
using LiberationFleet.Server.Application.Features.Library.Commands.UndenyLibraryRequest;
using LiberationFleet.Server.Application.Features.Library.Commands.DeleteLibraryOffering;
using LiberationFleet.Server.Application.Features.Library.Commands.ReportLibraryUnitLost;
using LiberationFleet.Server.Application.Features.Library.Commands.UpdateLibraryOffering;
using LiberationFleet.Server.Application.Features.Library.Commands.UpdateLibraryRequest;
using LiberationFleet.Server.Application.Features.Library.Commands.LibraryTasks;
using LiberationFleet.Server.Application.Features.Library.Contracts;
using LiberationFleet.Server.Application.Features.Library.Queries.GetDurableLibraryUnits;
using LiberationFleet.Server.Application.Features.Library.Queries.GetIncomingLibraryRequests;
using LiberationFleet.Server.Application.Features.Library.Queries.GetLibraryCategories;
using LiberationFleet.Server.Application.Features.Library.Queries.GetLibraryPriorityTierAudience;
using LiberationFleet.Server.Application.Features.Library.Queries.GetLibraryRequestDetail;
using LiberationFleet.Server.Application.Features.Library.Queries.GetLibraryRequestMessages;
using LiberationFleet.Server.Application.Features.Library.Queries.GetLibraryOfferingForEdit;
using LiberationFleet.Server.Application.Features.Library.Queries.GetLibraryOfferingUnits;
using LiberationFleet.Server.Application.Features.Library.Queries.GetLibraryUnitDetail;
using LiberationFleet.Server.Application.Features.Library.Queries.GetMyLibraryOfferings;
using LiberationFleet.Server.Application.Features.Library.Queries.GetMyLibraryRequests;
using LiberationFleet.Server.Application.Features.Library.Queries.GetStockLibraryOfferings;
using LiberationFleet.Server.Application.Features.Library.Queries.GetUnitActiveLibraryRequests;
using LiberationFleet.Server.Domain.Enums;
using LiberationFleet.Server.Filters;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LiberationFleet.Server.Controllers;

[ApiController]
[Route("api/library")]
[Authorize]
[ServiceFilter(typeof(LibraryAccessFilter))]
public class LibraryController(IMediator mediator) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories(
        [FromQuery] bool inUseOnly = false,
        [FromQuery] string? kind = null)
    {
        var result = await mediator.Send(new GetLibraryCategoriesQuery(inUseOnly, kind));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>
    /// Lists non-blocked crewmates/fleet-mates who can see a listing for the given tier
    /// (exact tier for consumable stock, or minimum-or-higher for services).
    /// </summary>
    [HttpGet("priority-tier-audience")]
    public async Task<IActionResult> GetPriorityTierAudience(
        [FromQuery] string? visibility = "CrewOnly",
        [FromQuery] int tier = 1,
        [FromQuery] string? matchMode = "Exact")
    {
        var result = await mediator.Send(new GetLibraryPriorityTierAudienceQuery(visibility, tier, matchMode));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("durable-units")]
    public async Task<IActionResult> GetDurableUnits(
        [FromQuery] string? search,
        [FromQuery] int[]? categoryIds,
        [FromQuery] int limit = 30,
        [FromQuery] int offset = 0)
    {
        var result = await mediator.Send(new GetDurableLibraryUnitsQuery(
            search,
            categoryIds ?? Array.Empty<int>(),
            limit,
            offset));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("offerings/{offeringId:int}/units")]
    public async Task<IActionResult> GetOfferingUnits(int offeringId)
    {
        var result = await mediator.Send(new GetLibraryOfferingUnitsQuery(offeringId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("consumable-units")]
    public async Task<IActionResult> GetConsumableUnits(
        [FromQuery] string? search,
        [FromQuery] int[]? categoryIds,
        [FromQuery] int limit = 30,
        [FromQuery] int offset = 0)
    {
        var result = await mediator.Send(new GetStockLibraryOfferingsQuery(
            LibraryOfferingKind.Consumable,
            search,
            categoryIds ?? Array.Empty<int>(),
            limit,
            offset));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("services-units")]
    public async Task<IActionResult> GetServicesUnits(
        [FromQuery] string? search,
        [FromQuery] int[]? categoryIds,
        [FromQuery] int limit = 30,
        [FromQuery] int offset = 0)
    {
        var result = await mediator.Send(new GetStockLibraryOfferingsQuery(
            LibraryOfferingKind.Service,
            search,
            categoryIds ?? Array.Empty<int>(),
            limit,
            offset));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("digital-units")]
    public async Task<IActionResult> GetDigitalUnits(
        [FromQuery] string? search,
        [FromQuery] int[]? categoryIds,
        [FromQuery] int limit = 30,
        [FromQuery] int offset = 0)
    {
        var result = await mediator.Send(new GetStockLibraryOfferingsQuery(
            LibraryOfferingKind.Digital,
            search,
            categoryIds ?? Array.Empty<int>(),
            limit,
            offset));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("offerings/mine")]
    public async Task<IActionResult> GetMyOfferings(
        [FromQuery] string? search,
        [FromQuery] int[]? categoryIds,
        [FromQuery] int limit = 30,
        [FromQuery] int offset = 0)
    {
        var result = await mediator.Send(new GetMyLibraryOfferingsQuery(search, categoryIds, limit, offset));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("offerings/{id:int}/edit")]
    public async Task<IActionResult> GetOfferingForEdit(int id)
    {
        var result = await mediator.Send(new GetLibraryOfferingForEditQuery(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("offerings/{id:int}")]
    public async Task<IActionResult> UpdateOffering(int id, [FromBody] UpdateLibraryOfferingRequest body)
    {
        LibraryOfferingVisibility? visibility = null;
        if (!string.IsNullOrWhiteSpace(body.Visibility))
        {
            if (!LibraryEnumParser.TryParseVisibility(body.Visibility, out var parsedVisibility))
            {
                return BadRequest(new LibraryOfferingOperationResponse
                {
                    Success = false,
                    Message = "Invalid visibility."
                });
            }

            visibility = parsedVisibility;
        }

        var result = await mediator.Send(new UpdateLibraryOfferingCommand(
            id,
            body.IsOutOfStock,
            visibility,
            body.ThumbnailResourceId,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.StockTier1,
            body.StockTier2,
            body.StockTier3,
            body.StockTier4,
            body.StockTier5,
            body.StockTier6,
            body.MinimumViewerTier,
            body.AllowedZipCodes,
            body.CountryCode,
            body.IsAdultContent));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("offerings/{id:int}")]
    public async Task<IActionResult> DeleteOffering(int id)
    {
        var result = await mediator.Send(new DeleteLibraryOfferingCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("units/{id:int}")]
    public async Task<IActionResult> GetUnitDetail(int id)
    {
        var result = await mediator.Send(new GetLibraryUnitDetailQuery(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("units/{unitId:int}/requests")]
    public async Task<IActionResult> GetUnitActiveRequests(int unitId)
    {
        var result = await mediator.Send(new GetUnitActiveLibraryRequestsQuery(unitId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("units/{id:int}/requests")]
    public async Task<IActionResult> CreateRequest(int id, [FromBody] CreateLibraryRequestRequest body)
    {
        var result = await mediator.Send(new CreateLibraryRequestCommand(
            id,
            body.Quantity,
            body.PurposePreview,
            body.NeededByStart,
            body.NeededByEnd,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.TimeZone));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("units/{id:int}/acquisitions")]
    public async Task<IActionResult> RecordAcquisition(int id, [FromBody] RecordLibraryAcquisitionRequest body)
    {
        var result = await mediator.Send(new RecordLibraryAcquisitionCommand(
            id,
            body.Quantity,
            body.PurposePreview,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("units/{id:int}/report-broken")]
    public async Task<IActionResult> ReportBroken(int id, [FromBody] ReportLibraryUnitBrokenRequest body)
    {
        var result = await mediator.Send(new ReportLibraryUnitBrokenCommand(
            id,
            body.ExplanationPreview,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("units/{id:int}/confirm-broken")]
    public async Task<IActionResult> ConfirmBroken(int id)
    {
        var result = await mediator.Send(new ConfirmLibraryUnitBrokenCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("units/{id:int}/report-fixed")]
    public async Task<IActionResult> ReportFixed(int id)
    {
        var result = await mediator.Send(new ReportLibraryUnitFixedCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("units/{id:int}/report-lost")]
    public async Task<IActionResult> ReportLost(int id)
    {
        var result = await mediator.Send(new ReportLibraryUnitLostCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("units/{id:int}/maintenance")]
    public async Task<IActionResult> RecordMaintenance(int id, [FromBody] RecordLibraryMaintenanceRequest body)
    {
        var result = await mediator.Send(new RecordLibraryMaintenanceCommand(
            id,
            body.Cost,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("requests/incoming")]
    public async Task<IActionResult> GetIncomingRequests()
    {
        var result = await mediator.Send(new GetIncomingLibraryRequestsQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("requests/mine")]
    public async Task<IActionResult> GetMyRequests()
    {
        var result = await mediator.Send(new GetMyLibraryRequestsQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("requests/{id:int}")]
    public async Task<IActionResult> GetRequestDetail(int id)
    {
        var result = await mediator.Send(new GetLibraryRequestDetailQuery(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("requests/{id:int}/messages")]
    public async Task<IActionResult> GetRequestMessages(
        int id,
        [FromQuery] int limit = 50,
        [FromQuery] int? beforeMessageId = null)
    {
        var result = await mediator.Send(new GetLibraryRequestMessagesQuery(id, limit, beforeMessageId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("requests/{id:int}/messages")]
    public async Task<IActionResult> SendRequestMessage(int id, [FromBody] SendLibraryRequestMessageRequest body)
    {
        var result = await mediator.Send(new SendLibraryRequestMessageCommand(
            id,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.MentionedUserIds));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("requests/{id:int}")]
    public async Task<IActionResult> UpdateRequest(int id, [FromBody] UpdateLibraryRequestRequest body)
    {
        var result = await mediator.Send(new UpdateLibraryRequestCommand(
            id,
            body.PurposePreview,
            body.NeededByStart,
            body.NeededByEnd,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.TimeZone));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("requests/{id:int}/cancel")]
    public async Task<IActionResult> CancelRequest(int id)
    {
        var result = await mediator.Send(new CancelLibraryRequestCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("requests/{id:int}/dismiss")]
    public async Task<IActionResult> DismissDeniedRequest(int id)
    {
        var result = await mediator.Send(new DismissDeniedLibraryRequestsCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("requests/denied/dismiss-all")]
    public async Task<IActionResult> DismissAllDeniedRequests()
    {
        var result = await mediator.Send(new DismissDeniedLibraryRequestsCommand());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("requests/{id:int}/complete")]
    public async Task<IActionResult> CompleteRequest(int id)
    {
        var result = await mediator.Send(new CompleteLibraryRequestCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("requests/{id:int}/deny")]
    public async Task<IActionResult> DenyRequest(int id)
    {
        var result = await mediator.Send(new DenyLibraryRequestCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("requests/{id:int}/undeny")]
    public async Task<IActionResult> UndenyRequest(int id)
    {
        var result = await mediator.Send(new UndenyLibraryRequestCommand(id));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("offerings")]
    public async Task<IActionResult> CreateOffering([FromBody] CreateLibraryOfferingRequest body)
    {
        if (!LibraryEnumParser.TryParseOfferingKind(body.Kind, out var kind))
        {
            return BadRequest(new LibraryOfferingOperationResponse
            {
                Success = false,
                Message = "Invalid offering kind."
            });
        }

        if (!LibraryEnumParser.TryParseFulfillmentMode(body.FulfillmentMode, out var fulfillmentMode))
        {
            return BadRequest(new LibraryOfferingOperationResponse
            {
                Success = false,
                Message = "Invalid fulfillment mode."
            });
        }

        if (!LibraryEnumParser.TryParseVisibility(body.Visibility, out var visibility))
        {
            return BadRequest(new LibraryOfferingOperationResponse
            {
                Success = false,
                Message = "Invalid visibility."
            });
        }

        var result = await mediator.Send(new CreateLibraryOfferingCommand(
            body.Title,
            body.DescriptionPreview,
            body.CategoryIds,
            body.ValuePerUnit,
            body.UnitLabel,
            body.Quantity,
            body.QuantityNotApplicable,
            body.StockTier1,
            body.StockTier2,
            body.StockTier3,
            body.StockTier4,
            body.StockTier5,
            body.StockTier6,
            body.MinimumViewerTier,
            body.CountryCode,
            body.AllowedZipCodes,
            body.ThumbnailResourceId,
            kind,
            fulfillmentMode,
            visibility,
            body.Nonce,
            body.Ciphertext,
            body.KeyVersion,
            body.IsAdultContent));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("tasks")]
    public async Task<IActionResult> GetTasks()
    {
        var result = await mediator.Send(new GetLibraryTasksQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("tasks/no-deadline")]
    public async Task<IActionResult> GetNoDeadlineTasks()
    {
        var result = await mediator.Send(new GetNoDeadlineLibraryTasksQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("tasks/{taskId:int}")]
    public async Task<IActionResult> GetTask(int taskId)
    {
        var result = await mediator.Send(new GetLibraryTaskDetailQuery(taskId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("tasks")]
    public async Task<IActionResult> CreateTask([FromBody] UpsertLibraryTaskRequest body)
    {
        var result = await mediator.Send(new CreateLibraryTaskCommand(body));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("tasks/{taskId:int}")]
    public async Task<IActionResult> UpdateTask(int taskId, [FromBody] UpsertLibraryTaskRequest body)
    {
        var result = await mediator.Send(new UpdateLibraryTaskCommand(taskId, body));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("tasks/{taskId:int}")]
    public async Task<IActionResult> DeleteTask(int taskId)
    {
        var result = await mediator.Send(new DeleteLibraryTaskCommand(taskId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("tasks/{taskId:int}/claim")]
    public async Task<IActionResult> ClaimTaskInstances(int taskId, [FromBody] LibraryTaskInstanceIdsRequest body)
    {
        var result = await mediator.Send(new ClaimLibraryTaskInstancesCommand(taskId, body.InstanceIds));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("tasks/{taskId:int}/unclaim")]
    public async Task<IActionResult> UnclaimTaskInstances(int taskId, [FromBody] LibraryTaskInstanceIdsRequest body)
    {
        var result = await mediator.Send(new UnclaimLibraryTaskInstancesCommand(taskId, body.InstanceIds));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("tasks/{taskId:int}/complete")]
    public async Task<IActionResult> CompleteTaskInstances(int taskId, [FromBody] LibraryTaskInstanceIdsRequest body)
    {
        var result = await mediator.Send(new CompleteLibraryTaskInstancesCommand(taskId, body.InstanceIds));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("tasks/{taskId:int}/complete-anytime")]
    public async Task<IActionResult> CompleteNoDeadlineTask(int taskId)
    {
        var result = await mediator.Send(new CompleteNoDeadlineLibraryTaskCommand(taskId));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("tasks/{taskId:int}/confirm")]
    public async Task<IActionResult> ConfirmTaskInstances(int taskId, [FromBody] LibraryTaskInstanceIdsRequest body)
    {
        var result = await mediator.Send(new ConfirmLibraryTaskInstancesCommand(
            taskId,
            body.InstanceIds,
            body.TitlePreview));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("tasks/{taskId:int}/reject-completion")]
    public async Task<IActionResult> RejectTaskInstances(int taskId, [FromBody] LibraryTaskInstanceIdsRequest body)
    {
        var result = await mediator.Send(new RejectLibraryTaskInstancesCommand(taskId, body.InstanceIds));
        return result.Success ? Ok(result) : BadRequest(result);
    }
}
