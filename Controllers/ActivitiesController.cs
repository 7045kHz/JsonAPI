using Microsoft.AspNetCore.Mvc;
using JsonAPI.Repositories;
using JsonAPI.DataModel;
using System.Linq;

namespace JsonAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ActivitiesController : ControllerBase
{
    private readonly IActivityRepository _repo;

    public ActivitiesController(IActivityRepository repo)
    {
        _repo = repo;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ActivityOutputModel>>> GetAll(CancellationToken cancellationToken)
    {
        var items = await _repo.GetAllActivitiesAsync(cancellationToken);
        return Ok(items);
    }

    [HttpGet("/api/activities/root")]
    public async Task<ActionResult<JsonAPI.DataModel.ActivitiesOutputRoot>> GetRoot(CancellationToken cancellationToken)
    {
        var items = await _repo.GetAllActivitiesAsync(cancellationToken);
        return Ok(new JsonAPI.DataModel.ActivitiesOutputRoot { ActivityOutputs = items.ToList() });
    }

 
    [HttpPost("batch")]
    public async Task<ActionResult<IEnumerable<JsonAPI.DataModel.ActivityOutputModel>>> CreateBatch([FromBody] IEnumerable<JsonAPI.DataModel.ActivityInputModel> models, CancellationToken cancellationToken)
    {
        if (models == null || !models.Any()) return BadRequest();

        var results = await _repo.AddActivitiesAsync(models, cancellationToken);

        return CreatedAtAction(nameof(GetAll), new { count = results.Count() }, results);
    }
}
