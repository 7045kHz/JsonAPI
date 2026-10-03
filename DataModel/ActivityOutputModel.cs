using System.Text.Json.Serialization;

namespace JsonAPI.DataModel;

 
public class ActivitiesOutputRoot
{
    [JsonPropertyName("activities")]
    public List<ActivityOutputModel> ActivityOutputs { get; set; } = new List<ActivityOutputModel>();
}

public class ActivityInsertResult
{
    [JsonPropertyName("activityId")]
    public int ActivityId { get; set; }

    [JsonPropertyName("hash")]
    public string? Hash { get; set; }
}


public class ActivityOutputModel
{
    [JsonPropertyName("ManifestId")]
    public int ManifestId
    {
        get; set;
    }
    [JsonPropertyName("activityId")]
    public int ActivityId { get; set; }
  
    [JsonPropertyName("activityName")]
    public string? ActivityName
    {
        get; set;
    }

    [JsonPropertyName("productVersion")]
    public string? ProductVersion
    {
        get; set;
    }

    [JsonPropertyName("runType")]
    public string? RunType
    {
        get; set;
    }

    [JsonPropertyName("activityDescription")]
    public string? ActivityDescription
    {
        get; set;
    }

    [JsonPropertyName("duration")]
    public int? Duration
    {
        get; set;
    }

    [JsonPropertyName("hash")]
    public string? Hash
    {
        get; set;
    }
    [JsonPropertyName("isMustRun")]
    public string? IsMustRun
    {
        get; set;
    }
    [JsonPropertyName("isStopAll")]
    public string? IsStopAll
    {
        get; set;
    }
    [JsonPropertyName("runParametersJson")]
    public Dictionary<string, string>? RunParametersJson
    {
        get; set;
    }

    [JsonPropertyName("runDependencies")]
    public RunDependencies? RunDependencies
    {
        get; set;
    }
    [JsonPropertyName("rawJson")]
    public string? RawJson
    {
        get; set;
    }
    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt
    {
        get; set;
    }
}

public class RunDependencies
{
    [JsonPropertyName("OnComplete")]
    public string? OnComplete
    {
        get; set;
    }

    [JsonPropertyName("OnFail")]
    public string? OnFail
    {
        get; set;
    }

    [JsonPropertyName("OnTimeout")]
    public string? OnTimeout
    {
        get; set;
    }

    [JsonPropertyName("OnInaccessible")]
    public string? OnInaccessible
    {
        get; set;
    }
}