using JsonAPI.DataModel;

namespace JsonAPI.Repositories;

public interface IActivityRepository
{
    Task<IEnumerable<ActivityOutputModel>> GetAllActivitiesAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<JsonAPI.DataModel.ActivityOutputModel>> AddActivitiesAsync(IEnumerable<JsonAPI.DataModel.ActivityInputModel> models, CancellationToken cancellationToken = default);
}
