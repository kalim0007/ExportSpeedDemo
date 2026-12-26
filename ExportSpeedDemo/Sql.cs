namespace ExportSpeedDemo
{
    /// <summary>All SQL in one place, so it is easy to review.</summary>
    public static class Sql
    {
        public const string CreateDatabase =
            "IF DB_ID(N'ExportSpeedDemo') IS NULL CREATE DATABASE ExportSpeedDemo";

        public static readonly string[] CreateTables =
        {
            "IF OBJECT_ID(N'dbo.StagingMeasurement') IS NOT NULL DROP TABLE dbo.StagingMeasurement",
            "IF OBJECT_ID(N'dbo.StagingResult') IS NOT NULL DROP TABLE dbo.StagingResult",
            "IF OBJECT_ID(N'dbo.ReportMeasurement') IS NOT NULL DROP TABLE dbo.ReportMeasurement",
            "IF OBJECT_ID(N'dbo.ReportResult') IS NOT NULL DROP TABLE dbo.ReportResult",
            "IF OBJECT_ID(N'dbo.RawResult') IS NOT NULL DROP TABLE dbo.RawResult",

            @"CREATE TABLE dbo.RawResult (
                Id int NOT NULL PRIMARY KEY,
                SerialNumber nvarchar(40) NOT NULL,
                Station nvarchar(40) NOT NULL,
                RecordedAt datetime2(0) NOT NULL,
                Payload nvarchar(max) NOT NULL)",

            @"CREATE TABLE dbo.ReportResult (
                ResultId int NOT NULL PRIMARY KEY,
                SerialNumber nvarchar(40) NOT NULL,
                Station nvarchar(40) NOT NULL,
                RecordedAt datetime2(0) NOT NULL,
                CONSTRAINT UQ_ReportResult UNIQUE (SerialNumber, Station, RecordedAt))",

            @"CREATE TABLE dbo.ReportMeasurement (
                ResultId int NOT NULL,
                Position int NOT NULL,
                Name nvarchar(40) NOT NULL,
                Value decimal(9, 3) NOT NULL,
                CONSTRAINT PK_ReportMeasurement PRIMARY KEY (ResultId, Position),
                CONSTRAINT FK_ReportMeasurement FOREIGN KEY (ResultId) REFERENCES dbo.ReportResult (ResultId))",

            // Staging tables have no keys or indexes: they only need to take in rows quickly.
            @"CREATE TABLE dbo.StagingResult (
                ResultId int NOT NULL,
                SerialNumber nvarchar(40) NOT NULL,
                Station nvarchar(40) NOT NULL,
                RecordedAt datetime2(0) NOT NULL)",

            @"CREATE TABLE dbo.StagingMeasurement (
                ResultId int NOT NULL,
                Position int NOT NULL,
                Name nvarchar(40) NOT NULL,
                Value decimal(9, 3) NOT NULL)"
        };

        public static readonly string[] ClearReportTables =
        {
            "DELETE FROM dbo.ReportMeasurement",
            "DELETE FROM dbo.ReportResult"
        };

        public static readonly string[] ClearStaging =
        {
            "TRUNCATE TABLE dbo.StagingMeasurement",
            "TRUNCATE TABLE dbo.StagingResult"
        };

        // Keeps the first copy of a result that was sent twice, and skips results exported earlier.
        public const string MoveResults =
            @"INSERT INTO dbo.ReportResult (ResultId, SerialNumber, Station, RecordedAt)
              SELECT s.ResultId, s.SerialNumber, s.Station, s.RecordedAt
              FROM (SELECT ResultId, SerialNumber, Station, RecordedAt,
                           ROW_NUMBER() OVER (PARTITION BY SerialNumber, Station, RecordedAt ORDER BY ResultId) AS CopyNumber
                    FROM dbo.StagingResult) AS s
              WHERE s.CopyNumber = 1
                AND NOT EXISTS (SELECT 1 FROM dbo.ReportResult AS r
                                WHERE r.SerialNumber = s.SerialNumber
                                  AND r.Station = s.Station
                                  AND r.RecordedAt = s.RecordedAt)";

        public const string MoveMeasurements =
            @"INSERT INTO dbo.ReportMeasurement (ResultId, Position, Name, Value)
              SELECT m.ResultId, m.Position, m.Name, m.Value
              FROM dbo.StagingMeasurement AS m
              INNER JOIN dbo.ReportResult AS r ON r.ResultId = m.ResultId
              WHERE NOT EXISTS (SELECT 1 FROM dbo.ReportMeasurement AS x
                                WHERE x.ResultId = m.ResultId AND x.Position = m.Position)";

        public const string ReadRawIds = "SELECT Id FROM dbo.RawResult ORDER BY Id";
        public const string ReadAllRaw = "SELECT Id, SerialNumber, Station, RecordedAt, Payload FROM dbo.RawResult ORDER BY Id";
        public const string ReadOneRaw = "SELECT Id, SerialNumber, Station, RecordedAt, Payload FROM dbo.RawResult WHERE Id = @id";

        public const string CountSameResult =
            "SELECT COUNT(*) FROM dbo.ReportResult WHERE SerialNumber = @serial AND Station = @station AND RecordedAt = @recorded";

        public const string InsertResult =
            "INSERT INTO dbo.ReportResult (ResultId, SerialNumber, Station, RecordedAt) VALUES (@id, @serial, @station, @recorded)";

        public const string InsertMeasurement =
            "INSERT INTO dbo.ReportMeasurement (ResultId, Position, Name, Value) VALUES (@id, @position, @name, @value)";

        public const string ReadReportResults =
            "SELECT ResultId, SerialNumber, Station, RecordedAt FROM dbo.ReportResult ORDER BY ResultId";

        public const string ReadReportMeasurements =
            "SELECT ResultId, Position, Name, Value FROM dbo.ReportMeasurement ORDER BY ResultId, Position";
    }
}
