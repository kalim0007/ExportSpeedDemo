using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Threading;

namespace ExportSpeedDemo
{
    /// <summary>
    /// The "after" version.
    /// 1. Read all raw results in one query and split them into batches.
    /// 2. Convert and bulk insert several batches at the same time, into staging tables.
    /// 3. Move everything to the report tables in one step, without the duplicates.
    /// </summary>
    public sealed class FastExporter
    {
        private const int BatchSize = 250;
        private const int TimeoutSeconds = 300;

        private readonly Database _database;

        public FastExporter(Database database)
        {
            _database = database;
        }

        public static int Workers
        {
            get { return Math.Max(2, Math.Min(4, Environment.ProcessorCount)); }
        }

        public void Run(IProgress<int> progress, CancellationToken cancel)
        {
            using (var connection = _database.Open())
                foreach (string statement in Sql.ClearStaging)
                    Database.Execute(connection, null, statement);

            int done = 0;
            BatchPipeline.Run(ReadAll(), BatchSize, Workers, (batch, stop) =>
            {
                List<ConvertedResult> converted = batch.ConvertAll(PayloadParser.Convert);

                // Safe to repeat: a failed attempt is rolled back, so no row is stored twice.
                Retry.Run(() => StoreInStaging(converted), Retry.IsTemporary, stop);
                progress.Report(Interlocked.Add(ref done, batch.Count));
            }, cancel);

            Retry.Run(MoveToReportTables, Retry.IsTemporary, cancel);
        }

        private IEnumerable<RawResult> ReadAll()
        {
            using (var connection = _database.Open())
            using (var command = new SqlCommand(Sql.ReadAllRaw, connection) { CommandTimeout = TimeoutSeconds })
            using (var reader = command.ExecuteReader())
                while (reader.Read())
                    yield return RawReader.Read(reader);
        }

        private void StoreInStaging(List<ConvertedResult> batch)
        {
            using (DataTable results = ToResultTable(batch))
            using (DataTable measurements = ToMeasurementTable(batch))
            using (var connection = _database.Open())
            using (SqlTransaction transaction = connection.BeginTransaction())
            {
                BulkInsert(connection, transaction, "dbo.StagingResult", results);
                BulkInsert(connection, transaction, "dbo.StagingMeasurement", measurements);
                transaction.Commit();
            }
        }

        private static void BulkInsert(SqlConnection connection, SqlTransaction transaction, string target, DataTable rows)
        {
            using (var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock, transaction))
            {
                bulk.DestinationTableName = target;
                bulk.BulkCopyTimeout = TimeoutSeconds;
                bulk.WriteToServer(rows);
            }
        }

        private void MoveToReportTables()
        {
            using (var connection = _database.Open())
            using (SqlTransaction transaction = connection.BeginTransaction())
            {
                Database.Execute(connection, transaction, Sql.MoveResults);
                Database.Execute(connection, transaction, Sql.MoveMeasurements);
                transaction.Commit();
            }
        }

        public static DataTable ToResultTable(List<ConvertedResult> batch)
        {
            var table = new DataTable();
            table.Columns.Add("ResultId", typeof(int));
            table.Columns.Add("SerialNumber", typeof(string));
            table.Columns.Add("Station", typeof(string));
            table.Columns.Add("RecordedAt", typeof(DateTime));
            foreach (ConvertedResult r in batch)
                table.Rows.Add(r.Source.Id, r.Source.SerialNumber, r.Source.Station, r.Source.RecordedAt);
            return table;
        }

        public static DataTable ToMeasurementTable(List<ConvertedResult> batch)
        {
            var table = new DataTable();
            table.Columns.Add("ResultId", typeof(int));
            table.Columns.Add("Position", typeof(int));
            table.Columns.Add("Name", typeof(string));
            table.Columns.Add("Value", typeof(decimal));
            foreach (ConvertedResult r in batch)
                foreach (Measurement m in r.Measurements)
                    table.Rows.Add(r.Source.Id, m.Position, m.Name, m.Value);
            return table;
        }
    }
}
