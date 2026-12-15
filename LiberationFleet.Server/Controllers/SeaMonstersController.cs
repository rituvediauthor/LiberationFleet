using System.Text.Json.Nodes;
using LiberationFleet.Server.Application.Features.SeaMonsters;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LiberationFleet.Server.Controllers;

[ApiController]
[Route("api/sea-monsters")]
[Authorize]
public class SeaMonstersController : ControllerBase
{
    private readonly IMediator _mediator;

    public SeaMonstersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var result = await _mediator.Send(new ListSeaMonstersQuery());
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("crew")]
    public async Task<IActionResult> ListCrew([FromQuery] bool activeOnly = true)
    {
        var result = await _mediator.Send(new ListCrewSeaMonstersQuery(activeOnly));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("find-targets")]
    public async Task<IActionResult> FindTargets([FromBody] FindSeaMonsterTargetsRequest body)
    {
        var result = await _mediator.Send(new FindSeaMonsterTargetsQuery(body.Amount));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateSeaMonsterRequest body)
    {
        var result = await _mediator.Send(new CreateSeaMonsterCommand(body));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] JsonObject body)
    {
        var result = await _mediator.Send(new UpdateSeaMonsterCommand(id, body));
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpPost("{id:int}/attack")]
    public async Task<IActionResult> Attack(int id, [FromBody] AttackMonsterRequest body)
    {
        var result = await _mediator.Send(new AttackSeaMonsterCommand(id, body.Amount, body.CrewPaymentPlatformId));
        return result.Success ? Ok(result) : BadRequest(result);
    }
}
