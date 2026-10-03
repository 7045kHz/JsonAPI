namespace JsonAPI.Services;

public enum ResponseDeliveryStatus
{
    Pending,
    Acknowledged,
    Expired
}

public sealed class ResponseDeliverySnapshot
{
    public required Guid ResponseId { get; init; }
    public required ResponseDeliveryStatus Status { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public required DateTimeOffset ExpiresAtUtc { get; init; }
    public int? ManifestId
    {
        get; init;
    }
    public DateTimeOffset? AcknowledgedAtUtc { get; init; }
}

public interface IResponseDeliveryTracker
{
    Task<ResponseDeliverySnapshot> RegisterAsync(int? manifestId, CancellationToken cancellationToken = default);
    Task<ResponseDeliverySnapshot?> GetStatusAsync(Guid responseId, CancellationToken cancellationToken = default);
    Task<ResponseDeliverySnapshot?> AcknowledgeAsync(Guid responseId, CancellationToken cancellationToken = default);
}
