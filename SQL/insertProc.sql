DECLARE @json NVARCHAR(MAX);
SET @json = N'{
  "activities": [
    {
      "activityName": "Connection",
      "productVersion": "1.01",
      "runType": "Must Run",
      "activityDescription": "Connection Test.",
      "duration": 5,
      "runDependencies": {
        "OnComplete": "Continue",
        "OnFail": "Exit",
        "OnTimeout": "Exit",
        "OnInaccessible": "Exit"
      }
    },
    {
      "activityName": "Boks",
      "productVersion": "12.2",
      "runType": "Optional",
      "activityDescription": "Boks Authentication.",
      "duration": 45,
      "runParameters": {
        "domain": "production"
      },
      "runDependencies": {
        "OnComplete": "Continue",
        "OnFail": "Exit",
        "OnTimeout": "Exit",
        "OnInaccessible": "Continue"
      }
    },
    {
      "activityName": "RHEL OS Patching",
      "productVersion": "2026-06-W1",
      "activityDescription": "RHEL OS Patching June Week 1.",
      "duration": 400,
      "runType": "Optional",

      "runParameters": {
        "os": "redhat.9",
        "logging": "extended"
      },
      "runDependencies": {
        "OnComplete": "Continue",
        "OnFail": "Exit",
        "OnTimeout": "Exit",
        "OnInaccessible": "Exit"
      }
    },
    {
      "activityName": "Bundle Builder",
      "productVersion": "5.000A",
      "activityDescription": "Bundle Builder.",
      "duration": 60,
      "runType": "Optional",
      "runParameters": {
        "os": "redhat.9",
        "dotNetVersion": "10.0"
      },
      "runDependencies": {
        "OnComplete": "Continue",
        "OnFail": "Continue",
        "OnTimeout": "Continue",
        "OnInaccessible": "Continue"
      }
    },
    {
      "activityName": "Bundle Runner",
      "productVersion": "6.000A",
      "activityDescription": "Bundle Runner.",
      "duration": 60,
      "runType": "Optional",
      "runParameters": {
        "os": "redhat.9",
        "dotNetVersion": "10.0"
      },
      "runDependencies": {
        "OnComplete": "Continue",
        "OnFail": "Continue",
        "OnTimeout": "Continue",
        "OnInaccessible": "Continue"
      }
    }
  ]
}
'
GO
CREATE PROCEDURE dbo.InsertActivitiesFromJson @Json nvarchar(max) 
AS BEGIN SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
    BEGIN  TRAN;
  
      ;WITH Parsed AS (
      SELECT
        JSON_VALUE(a.[value], '$.activityName') AS ActivityName,
        CASE WHEN JSON_VALUE(a.[value], '$.runType') <> 'Must Run' THEN NULL ELSE 'YES' END AS IsMustRun,
        CASE WHEN (
             JSON_VALUE(a.[value], '$.runDependencies.OnFail') = 'Exit'
          OR JSON_VALUE(a.[value], '$.runDependencies.OnInaccessible') = 'Exit'
          OR JSON_VALUE(a.[value], '$.runDependencies.OnTimeout') = 'Exit'
        ) THEN 'YES' ELSE  NULL END AS IsStopAll,
        JSON_VALUE(a.[value], '$.productVersion') AS ProductVersion,
        JSON_VALUE(a.[value], '$.runType') AS RunType,
        JSON_VALUE(a.[value], '$.activityDescription') AS ActivityDescription,
        TRY_CAST(JSON_VALUE(a.[value], '$.duration') AS INT) AS Duration,
        JSON_QUERY(a.[value], '$.runParameters') AS RunParametersJson,
        JSON_VALUE(a.[value], '$.runDependencies.OnComplete') AS OnComplete,
        JSON_VALUE(a.[value], '$.runDependencies.OnFail') AS OnFail,
        JSON_VALUE(a.[value], '$.runDependencies.OnTimeout') AS OnTimeout,
        JSON_VALUE(a.[value], '$.runDependencies.OnInaccessible') AS OnInaccessible,
        LOWER(SUBSTRING(sys.fn_varbintohexstr(HASHBYTES('SHA2_256', JSON_QUERY(a.[value]))), 3, 8000)) AS Hash,
        a.[value] AS RawJson
      FROM OPENJSON(@json, '$.activities') AS a
    )
    INSERT INTO dbo.Activities
      (ActivityName, IsMustRun, IsStopAll, ProductVersion, RunType, ActivityDescription,
       Duration, RunParametersJson, OnComplete, OnFail, OnTimeout, OnInaccessible, Hash, RawJson)
    SELECT
      p.ActivityName, p.IsMustRun, p.IsStopAll, p.ProductVersion, p.RunType, p.ActivityDescription,
      p.Duration, p.RunParametersJson, p.OnComplete, p.OnFail, p.OnTimeout, p.OnInaccessible, p.Hash, p.RawJson
    FROM Parsed p
    WHERE p.ActivityName IS NOT NULL
      AND NOT EXISTS (
        SELECT 1
        FROM dbo.Activities t
        WHERE t.ActivityName = p.ActivityName
          AND t.Hash = p.Hash
      );

    COMMIT TRAN;
END TRY
BEGIN CATCH
  IF XACT_STATE() <> 0
    ROLLBACK TRAN;

  -- Re-throw original error to preserve error number/state/message
  THROW;
END CATCH;
;WITH Parsed2 AS (
  SELECT
    JSON_VALUE(a.[value], '$.activityName') AS ActivityName,
    LOWER(SUBSTRING(sys.fn_varbintohexstr(HASHBYTES('SHA2_256', JSON_QUERY(a.[value]))), 3, 8000)) AS Hash 
  FROM OPENJSON(@json, '$.activities') AS a
) SELECT t.ActivityId,t.ActivityName, t.IsMustRun, t.IsStopAll, t.ProductVersion, t.RunType, t.ActivityDescription,
  t.Duration, t.RunParametersJson, t.OnComplete, t.OnFail, t.OnTimeout, t.OnInaccessible, t.Hash, t.RawJson
  FROM dbo.Activities t
  WHERE EXISTS (SELECT 1 FROM Parsed2 p WHERE t.ActivityName=p.ActivityName and t.Hash=p.Hash);

  END;
