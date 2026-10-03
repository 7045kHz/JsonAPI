using Microsoft.AspNetCore.Mvc;
using JsonAPI.Repositories;
using JsonAPI.DataModel;
using JsonAPI.Services;
using System.Linq;

namespace JsonAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ActivitiesController : ControllerBase
{
    private readonly IActivityRepository _repo;
    private readonly IResponseDeliveryTracker _responseDeliveryTracker;

    public ActivitiesController(IActivityRepository repo, IResponseDeliveryTracker responseDeliveryTracker)
    {
        _repo = repo;
        _responseDeliveryTracker = responseDeliveryTracker;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ActivityOutputModel>>> GetAll(CancellationToken cancellationToken)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, HttpContext.RequestAborted);
        var items = await _repo.GetAllActivitiesAsync(linkedCts.Token);
        if (!items.Any())
        {
            return NoContent();
        }
        var manifestId = items.FirstOrDefault()?.ManifestId;
        var receipt = await _responseDeliveryTracker.RegisterAsync(manifestId, linkedCts.Token);
        Response.Headers["X-Response-Id"] = receipt.ResponseId.ToString();
        Response.Headers["X-Delivery-Ack-Url"] = $"/api/activities/ack/{receipt.ResponseId}";
        Response.Headers["X-Delivery-Ack-Expires-At"] = receipt.ExpiresAtUtc.ToString("O");

        return Ok(items);
    }

    [HttpGet("/api/activities/root")]
    public async Task<ActionResult<JsonAPI.DataModel.ActivitiesOutputRoot>> GetRoot(CancellationToken cancellationToken)
    {
        var items = await _repo.GetAllActivitiesAsync(cancellationToken);
        return Ok(new JsonAPI.DataModel.ActivitiesOutputRoot { ActivityOutputs = items.ToList() });
    }

    [HttpGet("ack/{responseId:guid}")]
    public async Task<ActionResult> GetDeliveryStatus(Guid responseId, CancellationToken cancellationToken)
    {
        var snapshot = await _responseDeliveryTracker.GetStatusAsync(responseId, cancellationToken);
        if (snapshot is null)
        {
            return NotFound();
        }

        return Ok(ToDeliveryResponse(snapshot));
    }

    [HttpPost("ack/{responseId:guid}")]
    public async Task<ActionResult> AcknowledgeDelivery(Guid responseId, CancellationToken cancellationToken)
    {
        var snapshot = await _responseDeliveryTracker.AcknowledgeAsync(responseId, cancellationToken);
        if (snapshot is null)
        {
            return NotFound();
        }

        if (snapshot.Status == ResponseDeliveryStatus.Expired)
        {
            return Conflict(ToDeliveryResponse(snapshot));
        }

        return Ok(ToDeliveryResponse(snapshot));
    }

    [HttpPost("batch")]
    public async Task<ActionResult<IEnumerable<JsonAPI.DataModel.ActivityOutputModel>>> CreateBatch([FromBody] IEnumerable<JsonAPI.DataModel.ActivityInputModel> models, CancellationToken cancellationToken)
    {
        if (models == null || !models.Any()) return BadRequest();

        var results = await _repo.AddActivitiesAsync(models, cancellationToken);

        return CreatedAtAction(nameof(GetAll), new { count = results.Count() }, results);
    }

    private static object ToDeliveryResponse(ResponseDeliverySnapshot snapshot)
    {
        return new
        {
            responseId = snapshot.ResponseId,
            status = snapshot.Status.ToString(),
            createdAtUtc = snapshot.CreatedAtUtc,
            expiresAtUtc = snapshot.ExpiresAtUtc,
            acknowledgedAtUtc = snapshot.AcknowledgedAtUtc
        };
    }
}
