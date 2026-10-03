# JsonAPI

This is a small ASP.NET Core Web API (targeting .NET 8) that provides CRUD-style access to an Activities store.

Key points
- Uses Dapper and Microsoft.Data.SqlClient for lightweight data access.
- Reads SQL connection string from the environment variable `DATA_CONNECTION` or from configuration key `Data:Connection` (appsettings).
- Expects a SQL Server table `dbo.Activities` (see repository code for columns). The repository calls a stored procedure `dbo.InsertActivitiesFromJson` to perform idempotent batch inserts from JSON.

Available endpoints
- GET /api/activities
  - Returns all activities as JSON (ActivityOutputModel).
  - Adds delivery headers so clients can acknowledge full payload receipt:
    - `X-Response-Id`
    - `X-Delivery-Ack-Url`
    - `X-Delivery-Ack-Expires-At`
- GET /api/activities/root
  - Returns the activities wrapped in a root object: { "activities": [...] }
- POST /api/activities
  - Accepts a single ActivityInputModel JSON and inserts it. Returns the created ActivityOutputModel (including id, hash).
- POST /api/activities/batch
  - Accepts an array of ActivityInputModel objects, calls the stored proc to insert them, and returns the created ActivityOutputModel objects for inserted (or existing matching) rows.
- POST /api/activities/ack/{responseId}
  - Client acknowledgment endpoint for a previously returned `X-Response-Id`.
- GET /api/activities/ack/{responseId}
  - Returns current server-side delivery status (`Pending`, `Acknowledged`, or `Expired`).

Delivery tracking is persisted to SQL Server table `dbo.ResponseDeliveryLog`
(create it with `SQL/ResponseDeliveryLog.sql`). Each `GET /api/activities`
inserts a `Pending` row; a client ack updates it to `Acknowledged`; rows past
their expiration are marked `Expired` on next read.

Client example (C# ack flow)

```csharp
using System.Net.Http.Json;

using var http = new HttpClient
{
    BaseAddress = new Uri("https://localhost:5001")
};

var response = await http.GetAsync("/api/activities");
response.EnsureSuccessStatusCode();

var activities = await response.Content.ReadFromJsonAsync<List<ActivityOutputModel>>();

if (response.Headers.TryGetValues("X-Response-Id", out var values))
{
    var responseId = values.FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(responseId))
    {
        // Only ACK after successful full body read/parsing.
        var ackResponse = await http.PostAsync($"/api/activities/ack/{responseId}", content: null);
        ackResponse.EnsureSuccessStatusCode();
    }
}
```

Configuration and local TLS note
- Example connection string (development):
  Server=localhost,1433;Database=MyDb;User Id=sa;Password=YourPassword;Encrypt=True;TrustServerCertificate=True;
- For local/dev you may use `TrustServerCertificate=True` when the server certificate chain is not trusted. For production, ensure proper certificate trust and keep `Encrypt=True`.

Example activity JSON (batch payload)

{
  "activities": [
	{
	  "activityName": "Example",
	  "productVersion": "1.0",
	  "runType": "Must Run",
	  "activityDescription": "Example activity",
	  "duration": 60,
	  "runParameters": { "key": "value" },
	  "runDependencies": { "OnComplete": "Next" }
	}
  ]
}

How to run
- Set DATA_CONNECTION environment variable or add `Data:Connection` to appsettings.json.
- Build and run with Visual Studio or `dotnet run`.
- Use the provided endpoints to query and insert activities.

Dotnet-script test client
- Script path: `scripts/activities-ack-client.csx`
- Install dotnet-script tool (once): `dotnet tool install -g dotnet-script`
- Run against local API: `dotnet script scripts/activities-ack-client.csx`
- Run with custom args: `dotnet script scripts/activities-ack-client.csx -- https://localhost:7243 --insecure`
- Arguments:
  - first: base URL (optional, default `https://localhost:5001`)
  - `--insecure`: allow self-signed development certs

Failure-path test (ack never sent)
- Script path: `scripts/activities-ack-fail-client.csx`
- Receives the payload but never acknowledges, then verifies the server-side
  status goes `Pending` -> `Expired` and that a late ack is rejected with 409.
- For a fast run, start the API with a short timeout first:
  - `$env:DELIVERY_ACK_TIMEOUT_SECONDS = "30"; dotnet run --launch-profile https`
- Run: `dotnet script scripts/activities-ack-fail-client.csx -- https://localhost:7238 --insecure --wait 35`
  - `--wait <seconds>` must exceed the server ack timeout (default 120s).

Timeout environment variables
- `DELIVERY_ACK_TIMEOUT_SECONDS` - server-side ack window in seconds (API; falls
  back to `DeliveryTracking:AckTimeoutSeconds` config, then 120s, minimum 30s).
- `ACK_CLIENT_HTTP_TIMEOUT_SECONDS` - HttpClient timeout for the test scripts
  (default 60s).
- `ACK_CLIENT_WAIT_SECONDS` - expiry wait for the failure-path script
  (overridden by `--wait`).

Example test runs (PowerShell)

```powershell
# 1) Start the API with a short ACK timeout for testing
$env:DELIVERY_ACK_TIMEOUT_SECONDS = "30"
dotnet run --launch-profile https
```

```powershell
# 2) In another terminal: happy-path ACK test
dotnet script scripts/activities-ack-client.csx -- https://localhost:7238 --insecure
```

```powershell
# 3) In another terminal: failure-path (no ACK, then late ACK -> 409)
$env:ACK_CLIENT_WAIT_SECONDS = "35"
dotnet script scripts/activities-ack-fail-client.csx -- https://localhost:7238 --insecure
```

See the repository code under `Repositories/ActivityRepository.cs` and `Controllers/ActivitiesController.cs` for more implementation details.

For a full acknowledgement design walkthrough, see `docs/acknowledgement-flow.md`.

