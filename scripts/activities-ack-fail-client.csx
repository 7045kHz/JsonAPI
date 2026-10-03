using System.Net;
using System.Net.Http;
using System.Text.Json;

// Failure-path test: client receives the full payload but NEVER acknowledges.
// Expected: status stays Pending, becomes Expired after the server-side timeout,
// and a late ACK is rejected with 409 Conflict.
//
// OS environment variables:
//   DELIVERY_ACK_TIMEOUT_SECONDS    - server-side ack window (read by the API)
//   ACK_CLIENT_HTTP_TIMEOUT_SECONDS - HttpClient timeout for this script (default 60)
//   ACK_CLIENT_WAIT_SECONDS         - expiry wait for this script (overridden by --wait)
//
// For a fast run, start the API with a short timeout, e.g.:
//   $env:DELIVERY_ACK_TIMEOUT_SECONDS = "30"; dotnet run --launch-profile https
// then:
//   dotnet script scripts/activities-ack-fail-client.csx -- https://localhost:7238 --insecure --wait 35

var baseUrl = Args.ElementAtOrDefault(0) ?? "https://localhost:5001";
var insecure = Args.Any(a => string.Equals(a, "--insecure", StringComparison.OrdinalIgnoreCase));
var httpTimeoutSeconds = GetEnvInt("ACK_CLIENT_HTTP_TIMEOUT_SECONDS") ?? 60;
var waitIndex = Args.ToList().FindIndex(a => string.Equals(a, "--wait", StringComparison.OrdinalIgnoreCase));
var waitSeconds = waitIndex >= 0 && waitIndex + 1 < Args.Count && int.TryParse(Args[waitIndex + 1], out var w)
    ? w
    : GetEnvInt("ACK_CLIENT_WAIT_SECONDS") ?? 0;

var handler = new HttpClientHandler();
if (insecure)
{
    handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
}

var http = new HttpClient(handler)
{
    BaseAddress = new Uri(baseUrl, UriKind.Absolute),
    Timeout = TimeSpan.FromSeconds(httpTimeoutSeconds)
};

var failures = 0;

Console.WriteLine($"Calling GET {http.BaseAddress}api/activities ...");
var response = await http.GetAsync("/api/activities", HttpCompletionOption.ResponseHeadersRead);
response.EnsureSuccessStatusCode();
var payload = await response.Content.ReadAsStringAsync();
Console.WriteLine($"Received {payload.Length} bytes. Intentionally NOT sending ACK.");

var responseId = response.Headers.TryGetValues("X-Response-Id", out var ids) ? ids.FirstOrDefault() : null;
if (string.IsNullOrWhiteSpace(responseId))
{
    Console.WriteLine("FAIL: missing X-Response-Id header.");
    Environment.ExitCode = 1;
    return;
}

var ackUri = new Uri(http.BaseAddress!, $"/api/activities/ack/{responseId}");
var expiresAtUtc = TryGetExpiresAtUtc(response);

// 1) Immediately after receipt, server-side status must be Pending.
var status = await GetStatusAsync(ackUri);
Check(status is not null && status.Value.Status == "Pending",
    $"status is Pending right after receipt (actual: {status?.Status ?? "null"})");

if (waitSeconds > 0)
{
    if (expiresAtUtc.HasValue)
    {
        var secondsUntilExpiry = (int)Math.Ceiling((expiresAtUtc.Value - DateTimeOffset.UtcNow).TotalSeconds) + 1;
        if (secondsUntilExpiry > waitSeconds)
        {
            Console.WriteLine($"Provided wait ({waitSeconds}s) is shorter than remaining ack window ({secondsUntilExpiry}s). Using {secondsUntilExpiry}s.");
            waitSeconds = secondsUntilExpiry;
        }
    }

    Console.WriteLine($"Waiting {waitSeconds}s for the ack window to expire ...");
    await Task.Delay(TimeSpan.FromSeconds(waitSeconds));

    // 2) After the timeout, server-side status must be Expired.
    status = await GetStatusAsync(ackUri);
    Check(status is not null && status.Value.Status == "Expired",
        $"status is Expired after timeout (actual: {status?.Status ?? "null"})");

    // 3) A late ACK must be rejected with 409 Conflict.
    var lateAck = await http.PostAsync(ackUri, content: null);
    Check(lateAck.StatusCode == HttpStatusCode.Conflict,
        $"late ACK rejected with 409 Conflict (actual: {(int)lateAck.StatusCode} {lateAck.StatusCode})");
}
else
{
    Console.WriteLine("Skipping expiry checks (pass --wait <seconds> to validate expiration behavior).");
}

Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
Environment.ExitCode = failures == 0 ? 0 : 1;

async Task<(string Status, DateTimeOffset? AcknowledgedAtUtc)?> GetStatusAsync(Uri uri)
{
    var resp = await http.GetAsync(uri);
    if (!resp.IsSuccessStatusCode)
    {
        Console.WriteLine($"GET status endpoint returned {(int)resp.StatusCode}");
        return null;
    }

    using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
    var s = doc.RootElement.GetProperty("status").GetString() ?? string.Empty;
    DateTimeOffset? acked = doc.RootElement.TryGetProperty("acknowledgedAtUtc", out var a) && a.ValueKind == JsonValueKind.String
        ? a.GetDateTimeOffset()
        : null;
    return (s, acked);
}

void Check(bool condition, string description)
{
    if (condition)
    {
        Console.WriteLine($"PASS: {description}");
    }
    else
    {
        Console.WriteLine($"FAIL: {description}");
        failures++;
    }
}

DateTimeOffset? TryGetExpiresAtUtc(HttpResponseMessage response)
{
    if (!response.Headers.TryGetValues("X-Delivery-Ack-Expires-At", out var values))
    {
        return null;
    }

    var raw = values.FirstOrDefault();
    return DateTimeOffset.TryParse(raw, out var parsed) ? parsed : null;
}

int? GetEnvInt(string name)
{
    return int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : null;
}
