IF OBJECT_ID ('dbo.Activities', 'U') IS NOT NULL
DROP TABLE dbo.Activities;

CREATE TABLE
    dbo.Activities (
        ActivityId INT IDENTITY (1, 1) PRIMARY KEY,
        ActivityName VARCHAR(200) NOT NULL,
        ProductVersion VARCHAR(100) NULL,
        RunType VARCHAR(50) NULL,
        ActivityDescription VARCHAR(MAX) NULL,
        Duration INT NULL,
        -- Store arbitrary runParameters as JSON (nullable)
        RunParametersJson VARCHAR(MAX) NULL,
        -- Flattened runDependencies
        OnComplete VARCHAR(50) NULL,
        OnFail VARCHAR(50) NULL,
        OnTimeout VARCHAR(50) NULL,
        OnInaccessible VARCHAR(50) NULL,
        IsMustRun VARCHAR(50) NULL,
        IsStopAll VARCHAR(50) NULL,
        -- Hash of the activity (e.g., SHA256 hex). Nullable.
        Hash VARCHAR(128) NULL,
        CreatedAt DATETIME2 (3) NOT NULL DEFAULT SYSUTCDATETIME (),
        RawJson VARCHAR(max)
    );

-- Optional: ensure RunParametersJson is valid JSON when not NULL
ALTER TABLE dbo.Activities ADD CONSTRAINT CK_Activities_RunParametersJson_IsJson CHECK (
    RunParametersJson IS NULL
    OR ISJSON (RunParametersJson) = 1
);
IF OBJECT_ID ('dbo.ActivitiesManifest', 'U') IS NOT NULL
DROP TABLE dbo.ActivitiesManifest;

CREATE TABLE
    dbo.ActivitiesManifest (
        ManifestId INT IDENTITY (1, 1) PRIMARY KEY,
        Status VARCHAR(200) NOT NULL,
        UtcDateTime DATETIME2 (3) NOT NULL DEFAULT SYSUTCDATETIME ()
    );

-- Response delivery tracking log used by ACK endpoints
IF OBJECT_ID ('dbo.ResponseDeliveryLog', 'U') IS NOT NULL
DROP TABLE dbo.ResponseDeliveryLog;

CREATE TABLE
    dbo.ResponseDeliveryLog (
        ResponseId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        Status VARCHAR(20) NOT NULL,
        CreatedAtUtc DATETIMEOFFSET (3) NOT NULL,
        ExpiresAtUtc DATETIMEOFFSET (3) NOT NULL,
        AcknowledgedAtUtc DATETIMEOFFSET (3) NULL
    );
GO
CREATE PROCEDURE dbo.GetAllActivities
AS
BEGIN
 DECLARE @ManifestId INT;

 INSERT INTO dbo.ActivitiesManifest (Status) VALUES ('Created');
 SET @ManifestId = SCOPE_IDENTITY();

SELECT [ManifestId] = @ManifestId, ActivityId,ActivityName, ProductVersion, RunType, ActivityDescription, Duration, RunParametersJson, OnComplete, OnFail, OnTimeout, OnInaccessible, IsMustRun, IsStopAll, Hash, RawJson, CreatedAt
FROM dbo.Activities (NOLOCK)
    ;
END;