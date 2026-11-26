-- =============================================================================
-- Schema för kväll 7. Körs av 00b-create-app-user.ps1 (kan köras om utan fel).
--
-- Den unika nyckeln (DeviceId, Seq) är idempotensens fundament: oavsett hur många
-- gånger ett mätvärde levereras kan det bara bli EN rad. Allt annat (MessageId på
-- Service Bus, omförsök, klientens dedupe) är extra skydd ovanpå detta.
-- Alla tider lagras som UTC.
-- =============================================================================
IF OBJECT_ID(N'dbo.Telemetry', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Telemetry
    (
        Id           bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Telemetry PRIMARY KEY NONCLUSTERED,
        DeviceId     nvarchar(64)  NOT NULL,
        Seq          bigint        NOT NULL,
        MeasuredAt   datetime2(3)  NOT NULL,
        ReceivedAt   datetime2(3)  NOT NULL,
        TemperatureC float         NOT NULL,
        PressureHpa  float         NOT NULL,
        HumidityPct  float         NOT NULL,
        StoredAt     datetime2(3)  NOT NULL CONSTRAINT DF_Telemetry_StoredAt DEFAULT (SYSUTCDATETIME())
    );
END;
GO

-- Idempotensnyckeln.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Telemetry_Device_Seq' AND object_id = OBJECT_ID(N'dbo.Telemetry'))
    CREATE UNIQUE CLUSTERED INDEX UX_Telemetry_Device_Seq ON dbo.Telemetry (DeviceId, Seq);
GO

-- Historikfrågor: "värden senaste 24 timmarna", sorterade på mättid.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Telemetry_MeasuredAt' AND object_id = OBJECT_ID(N'dbo.Telemetry'))
    CREATE INDEX IX_Telemetry_MeasuredAt ON dbo.Telemetry (MeasuredAt) INCLUDE (DeviceId, Seq, ReceivedAt, TemperatureC, PressureHpa, HumidityPct);
