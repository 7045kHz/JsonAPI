using System.Data;
using Microsoft.Data.SqlClient;
using Dapper;
using System.Text.Json;
using JsonAPI.DataModel;

namespace JsonAPI.Repositories;

public class ActivityRepository : IActivityRepository
{
    private readonly string _connectionString;

    public ActivityRepository(Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        // prefer environment variable, fallback to configuration (e.g., appsettings.json: Data:Connection)
        _connectionString = Environment.GetEnvironmentVariable("DATA_CONNECTION")
            ?? configuration["Data:Connection"]
            ?? throw new InvalidOperationException("Connection string not found. Set DATA_CONNECTION env var or Data:Connection in configuration.");
    }



    public async Task<IEnumerable<JsonAPI.DataModel.ActivityOutputModel>> AddActivitiesAsync(IEnumerable<JsonAPI.DataModel.ActivityInputModel> models, CancellationToken cancellationToken = default)
    {
        // Wrap models into { "activities": [ ... ] } expected by stored procedure
        var payload = new { activities = models };
        var json = JsonSerializer.Serialize(payload);

        using var conn = CreateConnection();
        await conn.OpenAsync(cancellationToken);

        // Call stored procedure which inserts and returns matching rows
        var rows = await conn.QueryAsync<ActivityInsertedRow>(new CommandDefinition(
            "dbo.InsertActivitiesFromJson",
            new { Json = json },
            commandType: System.Data.CommandType.StoredProcedure,
            cancellationToken: cancellationToken));

        var results = rows.Select(r => new ActivityOutputModel
        {
            ActivityId = r.ActivityId,
            ActivityName = r.ActivityName,
            ProductVersion = r.ProductVersion,
            RunType = r.RunType,
            ActivityDescription = r.ActivityDescription,
            Duration = r.Duration,
            Hash = r.Hash,
            IsMustRun = r.IsMustRun,
            IsStopAll = r.IsStopAll,
            RunParametersJson = TryParseRunParameters(r.RunParametersJson),
            RunDependencies = new RunDependencies
            {
                OnComplete = r.OnComplete,
                OnFail = r.OnFail,
                OnTimeout = r.OnTimeout,
                OnInaccessible = r.OnInaccessible,
            },
            RawJson = r.RawJson
        }).ToList();

        return results;
    }

    private class ActivityInsertedRow
    {
        public int ActivityId { get; set; }
        public string? ActivityName { get; set; }
        public string? IsMustRun { get; set; }
        public string? IsStopAll { get; set; }
        public string? ProductVersion { get; set; }
        public string? RunType { get; set; }
        public string? ActivityDescription { get; set; }
        public int? Duration { get; set; }
        public string? RunParametersJson { get; set; }
        public string? OnComplete { get; set; }
        public string? OnFail { get; set; }
        public string? OnTimeout { get; set; }
        public string? OnInaccessible { get; set; }
        public string? Hash { get; set; }
        public string? RawJson { get; set; }
    }

    private SqlConnection CreateConnection() => new SqlConnection(_connectionString);

    public async Task<IEnumerable<ActivityOutputModel>> GetAllActivitiesAsync(CancellationToken cancellationToken = default)
    {
        const string sql = @"SELECT ActivityId,ActivityName, ProductVersion, RunType, ActivityDescription, Duration, RunParametersJson, OnComplete, OnFail, OnTimeout, OnInaccessible, IsMustRun, IsStopAll, Hash, RawJson, CreatedAt
FROM dbo.Activities";

        using var conn = CreateConnection();
        var rows = await conn.QueryAsync<ActivityRow>(new CommandDefinition(sql, cancellationToken: cancellationToken));

        var result = rows.Select(r => new ActivityOutputModel
        {
            ActivityId = r.ActivityId,
            ActivityName = r.ActivityName,
            ProductVersion = r.ProductVersion,
            RunType = r.RunType,
            ActivityDescription = r.ActivityDescription,
            Duration = r.Duration,
            Hash = r.Hash,
            IsMustRun = r.IsMustRun,
            IsStopAll = r.IsStopAll,
            RunParametersJson = TryParseRunParameters(r.RunParametersJson),
            RunDependencies = new JsonAPI.DataModel.RunDependencies
            {
                OnComplete = r.OnComplete,
                OnFail = r.OnFail,
                OnTimeout = r.OnTimeout,
                OnInaccessible = r.OnInaccessible,
            },
            RawJson = r.RawJson,
            CreatedAt = r.CreatedAt
        });

        return result;
    }

    private static Dictionary<string, string>? TryParseRunParameters(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;

            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                dict[prop.Name] = prop.Value.GetRawText().Trim('"');
            }

            return dict;
        }
        catch
        {
            return null;
        }
    }

    private class ActivityRow
    {
        public int ActivityId { get; set; }
        public string ActivityName { get; set; } = string.Empty;
        public string? ProductVersion { get; set; }
        public string? RunType { get; set; }
        public string? ActivityDescription { get; set; }
        public int? Duration { get; set; }
        public string? RunParametersJson { get; set; }
        public string? OnComplete { get; set; }
        public string? OnFail { get; set; }
        public string? OnTimeout { get; set; }
        public string? OnInaccessible { get; set; }
        public string? IsMustRun { get; set; }
        public string? IsStopAll { get; set; }
        public string? Hash { get; set; }
        public string? RawJson { get; set; }
        public DateTime CreatedAt
        {
            get; set;
        }
    }
}
