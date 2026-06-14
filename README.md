# JsonAPI

This is a small ASP.NET Core Web API (targeting .NET 8) that provides CRUD-style access to an Activities store.

Key points
- Uses Dapper and Microsoft.Data.SqlClient for lightweight data access.
- Reads SQL connection string from the environment variable `DATA_CONNECTION` or from configuration key `Data:Connection` (appsettings).
- Expects a SQL Server table `dbo.Activities` (see repository code for columns). The repository calls a stored procedure `dbo.InsertActivitiesFromJson` to perform idempotent batch inserts from JSON.

Available endpoints
- GET /api/activities
  - Returns all activities as JSON (ActivityOutputModel).
- GET /api/activities/root
  - Returns the activities wrapped in a root object: { "activities": [...] }
- POST /api/activities
  - Accepts a single ActivityInputModel JSON and inserts it. Returns the created ActivityOutputModel (including id, hash).
- POST /api/activities/batch
  - Accepts an array of ActivityInputModel objects, calls the stored proc to insert them, and returns the created ActivityOutputModel objects for inserted (or existing matching) rows.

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

See the repository code under `Repositories/ActivityRepository.cs` and `Controllers/ActivitiesController.cs` for more implementation details.

