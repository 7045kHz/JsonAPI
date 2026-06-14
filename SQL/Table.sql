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