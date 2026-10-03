# Acknowledgement Flow

This document describes how response acknowledgement works for `GET /api/activities`, how statuses transition, and how database rows are updated.

## Purpose

The API cannot prove payload delivery at HTTP transport level alone. Instead, it uses an application-level acknowledgement flow:

1. Server returns activities and a `responseId` in response headers.
2. Client processes the full payload.
3. Client calls the ACK endpoint with that `responseId`.
4. Server marks delivery status and updates manifest status.

## Endpoints involved

- `GET /api/activities`
  - Returns activities.
  - Adds headers:
	- `X-Response-Id`
	- `X-Delivery-Ack-Url`
	- `X-Delivery-Ack-Expires-At`
- `GET /api/activities/ack/{responseId}`
  - Returns current delivery state.
  - Also evaluates expiry and marks rows `Expired` when needed.
- `POST /api/activities/ack/{responseId}`
  - Attempts acknowledgement.
  - Returns `200` for valid ACK, `409` when already expired, `404` when unknown `responseId`.

## Database tables and status mapping

### `dbo.ResponseDeliveryLog`
Tracks delivery state per response:

- `Pending`
- `Acknowledged`
- `Expired`

### `dbo.ActivitiesManifest`
Tracks manifest state for the response batch:

- `Created` (from `dbo.GetAllActivities` proc)
- `Pending` (when response is registered)
- `Accepted` (when ACK succeeds before expiry)
- `Expired` (when response expires without ACK)

## Mermaid sequence diagram

```mermaid
sequenceDiagram
	autonumber
	participant C as Client
	participant API as ActivitiesController
	participant R as SqlResponseDeliveryTracker
	participant DB as SQL Server

	C->>API: GET /api/activities
	API->>DB: EXEC dbo.GetAllActivities
	DB-->>API: activities + ManifestId
	API->>R: RegisterAsync(manifestId)
	R->>DB: INSERT ResponseDeliveryLog(Status=Pending)
	R->>DB: UPDATE ActivitiesManifest(Status=Pending)
	R-->>API: responseId + expiresAtUtc
	API-->>C: 200 + payload + ACK headers

	alt ACK before expiry
		C->>API: POST /api/activities/ack/{responseId}
		API->>R: AcknowledgeAsync(responseId)
		R->>DB: UPDATE ResponseDeliveryLog -> Acknowledged
		R->>DB: UPDATE ActivitiesManifest -> Accepted
		API-->>C: 200 (Acknowledged)
	else No ACK until timeout
		C->>API: GET /api/activities/ack/{responseId}
		API->>R: GetStatusAsync(responseId)
		R->>DB: UPDATE ActivitiesManifest -> Expired
		R->>DB: UPDATE ResponseDeliveryLog -> Expired
		API-->>C: 200 (Expired)
	end

	alt Late ACK after expiry
		C->>API: POST /api/activities/ack/{responseId}
		API->>R: AcknowledgeAsync(responseId)
		R-->>API: status remains Expired
		API-->>C: 409 Conflict
	end
```

## State transitions

### ResponseDeliveryLog

- Initial: `Pending`
- `Pending -> Acknowledged` when ACK arrives before `ExpiresAtUtc`
- `Pending -> Expired` when status is queried/acknowledged after timeout
- `Acknowledged` and `Expired` are terminal for ACK behavior

### ActivitiesManifest

- Initial from proc: `Created`
- `Created/Pending -> Pending` when response registration occurs
- `Pending -> Accepted` when ACK succeeds on time
- `Pending -> Expired` when response times out

## Expiry behavior details

Expiry is evaluated on demand (lazy evaluation), not by a background scheduler.

That means a row can remain physically `Pending` until one of these happens:

- `GET /api/activities/ack/{responseId}`
- `POST /api/activities/ack/{responseId}`

When evaluated after timeout:

- `ResponseDeliveryLog.Status` is set to `Expired` (if not already acknowledged)
- `ActivitiesManifest.Status` is set to `Expired`

## Configuration

Server-side ACK timeout is controlled by:

- Environment variable: `DELIVERY_ACK_TIMEOUT_SECONDS`
- Fallback config key: `DeliveryTracking:AckTimeoutSeconds`
- Default: `120` seconds
- Minimum enforced value: `30` seconds

## Implementation locations

- Controller: `Controllers/ActivitiesController.cs`
- Tracker contract: `Services/ResponseDeliveryTracker.cs`
- SQL-backed tracker logic: `Services/SqlResponseDeliveryTracker.cs`
- Schema/proc script: `SQL/Table.sql`

## Schema note

`SqlResponseDeliveryTracker` expects `dbo.ResponseDeliveryLog` to include `ManifestId` (nullable int) so manifest transitions can be linked to the response row.

If your local table was created from an older script revision, ensure that column exists before running ACK flow tests.
