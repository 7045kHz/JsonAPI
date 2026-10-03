using System.Net;
using System.Net.Http;
using System.Text.Json;

var baseUrl = Args.ElementAtOrDefault(0) ?? "https://localhost:5001";
var insecure = Args.Any(a => string.Equals(a, "--insecure", StringComparison.OrdinalIgnoreCase));
var httpTimeoutSeconds = GetEnvInt("ACK_CLIENT_HTTP_TIMEOUT_SECONDS") ?? 60;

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

Console.WriteLine($"Calling GET {http.BaseAddress}api/activities ...");
var response = await http.GetAsync("/api/activities", HttpCompletionOption.ResponseHeadersRead);
Console.WriteLine($"GET status: {(int)response.StatusCode} {response.StatusCode}");
response.EnsureSuccessStatusCode();

var payload = await response.Content.ReadAsStringAsync();
var activityCount = CountActivities(payload);
Console.WriteLine(activityCount is null
    ? "Received payload (non-array JSON)."
    : $"Received payload with {activityCount.Value} activities.");

if (!response.Headers.TryGetValues("X-Response-Id", out var responseIds))
{
    throw new InvalidOperationException("Missing X-Response-Id header. Delivery tracking is not available for this response.");
}

var responseId = responseIds.FirstOrDefault();
if (string.IsNullOrWhiteSpace(responseId))
{
    throw new InvalidOperationException("X-Response-Id was present but empty.");
}

var ackPath = $"/api/activities/ack/{responseId}";
if (response.Headers.TryGetValues("X-Delivery-Ack-Url", out var ackUrls))
{
    var headerAckUrl = ackUrls.FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(headerAckUrl))
    {
        ackPath = headerAckUrl;
    }
}

var ackUri = ResolveUri(http.BaseAddress!, ackPath);
Console.WriteLine($"Posting ACK to {ackUri}");
var ackResponse = await http.PostAsync(ackUri, content: null);
var ackBody = await ackResponse.Content.ReadAsStringAsync();
Console.WriteLine($"ACK status: {(int)ackResponse.StatusCode} {ackResponse.StatusCode}");
if (!string.IsNullOrWhiteSpace(ackBody))
{
    Console.WriteLine(ackBody);
}
ackResponse.EnsureSuccessStatusCode();

Console.WriteLine($"Reading ACK status from {ackUri}");
var statusResponse = await http.GetAsync(ackUri);
var statusBody = await statusResponse.Content.ReadAsStringAsync();
Console.WriteLine($"Status endpoint result: {(int)statusResponse.StatusCode} {statusResponse.StatusCode}");
if (!string.IsNullOrWhiteSpace(statusBody))
{
    Console.WriteLine(statusBody);
}
statusResponse.EnsureSuccessStatusCode();

Console.WriteLine("Done.");

static int? CountActivities(string payload)
{
    using var doc = JsonDocument.Parse(payload);
    return doc.RootElement.ValueKind == JsonValueKind.Array
        ? doc.RootElement.GetArrayLength()
        : null;
}

static Uri ResolveUri(Uri baseAddress, string pathOrUrl)
{
    return Uri.TryCreate(pathOrUrl, UriKind.Absolute, out var absolute)
        ? absolute
        : new Uri(baseAddress, pathOrUrl);
}

static int? GetEnvInt(string name)
{
    return int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : null;
}
