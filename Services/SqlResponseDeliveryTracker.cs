using Dapper;
using Microsoft.Data.SqlClient;

namespace JsonAPI.Services;

public sealed class SqlResponseDeliveryTracker : IResponseDeliveryTracker
{
    private readonly string _connectionString;
    private readonly TimeSpan _ackTimeout;

    public SqlResponseDeliveryTracker(IConfiguration configuration)
    {
        _connectionString = Environment.GetEnvironmentVariable("DATA_CONNECTION")
            ?? configuration["Data:Connection"]
            ?? throw new InvalidOperationException("Connection string not found. Set DATA_CONNECTION env var or Data:Connection in configuration.");

        var ackTimeoutSeconds = GetIntSetting(configuration, "DELIVERY_ACK_TIMEOUT_SECONDS", "DeliveryTracking:AckTimeoutSeconds") ?? 120;
        _ackTimeout = TimeSpan.FromSeconds(Math.Max(30, ackTimeoutSeconds));
    }

    private static int? GetIntSetting(IConfiguration configuration, string environmentVariable, string configKey)
    {
        if (int.TryParse(Environment.GetEnvironmentVariable(environmentVariable), out var fromEnvironment))
        {
            return fromEnvironment;
        }

        return configuration.GetValue<int?>(configKey);
    }

    public async Task<ResponseDeliverySnapshot> RegisterAsync(int? manifestId, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var snapshot = new ResponseDeliverySnapshot
        {
            ResponseId = Guid.NewGuid(),
            Status = ResponseDeliveryStatus.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.Add(_ackTimeout),
            ManifestId = manifestId
        };

        const string sql = @"INSERT INTO dbo.ResponseDeliveryLog (ResponseId, Status, CreatedAtUtc, ExpiresAtUtc, AcknowledgedAtUtc, ManifestId)
VALUES (@ResponseId, @Status, @CreatedAtUtc, @ExpiresAtUtc, NULL, @ManifestId);

UPDATE dbo.ActivitiesManifest
SET Status = @PendingStatus
WHERE ManifestId = @ManifestId
    AND Status != @PendingStatus;";

        using var conn = CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            snapshot.ResponseId,
            Status = snapshot.Status.ToString(),
            PendingStatus = ResponseDeliveryStatus.Pending.ToString(),
            snapshot.CreatedAtUtc,
            snapshot.ExpiresAtUtc,
            snapshot.ManifestId
        }, cancellationToken: cancellationToken));

        return snapshot;
    }

    public async Task<ResponseDeliverySnapshot?> GetStatusAsync(Guid responseId, CancellationToken cancellationToken = default)
    {
        const string sql = @"SELECT ResponseId, Status, CreatedAtUtc, ExpiresAtUtc, AcknowledgedAtUtc, ManifestId
FROM dbo.ResponseDeliveryLog
WHERE ResponseId = @ResponseId;";

        using var conn = CreateConnection();
        var row = await conn.QuerySingleOrDefaultAsync<DeliveryRow>(new CommandDefinition(sql, new { ResponseId = responseId }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return null;
        }

        await ApplyExpirationIfNeededAsync(conn, row, DateTimeOffset.UtcNow, cancellationToken);
        return ToSnapshot(row);
    }

    public async Task<ResponseDeliverySnapshot?> AcknowledgeAsync(Guid responseId, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        const string sql = @"
UPDATE dbo.ResponseDeliveryLog
SET Status = @AcknowledgedStatus, AcknowledgedAtUtc = @Now
WHERE ResponseId = @ResponseId
    AND AcknowledgedAtUtc IS NULL
    AND @Now <= ExpiresAtUtc;

UPDATE dbo.ActivitiesManifest
SET Status = @AcceptedStatus
WHERE ManifestId = (
    SELECT ManifestId
    FROM dbo.ResponseDeliveryLog
    WHERE ResponseId = @ResponseId
        AND AcknowledgedAtUtc IS NOT NULL
)
AND Status != @AcceptedStatus;

SELECT ResponseId, Status, CreatedAtUtc, ExpiresAtUtc, AcknowledgedAtUtc, ManifestId
FROM dbo.ResponseDeliveryLog
WHERE ResponseId = @ResponseId;";

        using var conn = CreateConnection();
        var row = await conn.QuerySingleOrDefaultAsync<DeliveryRow>(new CommandDefinition(sql, new
        {
            ResponseId = responseId,
            AcknowledgedStatus = ResponseDeliveryStatus.Acknowledged.ToString(),
            AcceptedStatus = "Accepted",
            Now = now
        }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return null;
        }

        await ApplyExpirationIfNeededAsync(conn, row, now, cancellationToken);
        return ToSnapshot(row);
    }

    private static async Task ApplyExpirationIfNeededAsync(SqlConnection conn, DeliveryRow row, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (row.AcknowledgedAtUtc is not null || now <= row.ExpiresAtUtc
            || string.Equals(row.Status, ResponseDeliveryStatus.Expired.ToString(), StringComparison.Ordinal))
        {
            return;
        }

        const string sql = @"
UPDATE dbo.ActivitiesManifest
SET Status = @ExpiredStatus
WHERE ManifestId = (
    SELECT ManifestId
    FROM dbo.ResponseDeliveryLog
    WHERE ResponseId = @ResponseId
)
AND Status != @ExpiredStatus;

UPDATE dbo.ResponseDeliveryLog
SET Status = @ExpiredStatus
WHERE ResponseId = @ResponseId AND AcknowledgedAtUtc IS NULL;";

        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            row.ResponseId,
            ExpiredStatus = ResponseDeliveryStatus.Expired.ToString()
        }, cancellationToken: cancellationToken));

        row.Status = ResponseDeliveryStatus.Expired.ToString();
    }

    private static ResponseDeliverySnapshot ToSnapshot(DeliveryRow row)
    {
        return new ResponseDeliverySnapshot
        {
            ResponseId = row.ResponseId,
            Status = Enum.TryParse<ResponseDeliveryStatus>(row.Status, out var status) ? status : ResponseDeliveryStatus.Pending,
            CreatedAtUtc = row.CreatedAtUtc,
            ExpiresAtUtc = row.ExpiresAtUtc,
            ManifestId = row.ManifestId,
            AcknowledgedAtUtc = row.AcknowledgedAtUtc
        };
    }

    private SqlConnection CreateConnection() => new SqlConnection(_connectionString);

    private sealed class DeliveryRow
    {
        public Guid ResponseId { get; set; }
        public int? ManifestId
        {
            get; set;
        }
        public string Status { get; set; } = string.Empty;
        public DateTimeOffset CreatedAtUtc { get; set; }
        public DateTimeOffset ExpiresAtUtc { get; set; }
        public DateTimeOffset? AcknowledgedAtUtc { get; set; }
    }
}
