using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Threading;

namespace ExportSpeedDemo
{
    /// <summary>
    /// The "before" version: one result at a time, and one database call for every row.
    /// There are no artificial delays. It is slow only because of the number of calls.
    /// </summary>
    public sealed class SlowExporter
    {
        private readonly Database _database;

        public SlowExporter(Database database)
        {
            _database = database;
        }

        public void Run(IProgress<int> progress, CancellationToken cancel)
        {
            var ids = new List<int>();
            using (var connection = _database.Open())
            {
                using (var command = new SqlCommand(Sql.ReadRawIds, connection))
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                        ids.Add(reader.GetInt32(0));

                int done = 0;
                foreach (int id in ids)
                {
                    cancel.ThrowIfCancellationRequested();

                    RawResult raw = ReadOne(connection, id);          // 1 call
                    if (!AlreadyExported(connection, raw))            // 1 call
                    {
                        ConvertedResult converted = PayloadParser.Convert(raw);
                        InsertResult(connection, raw);                // 1 call
                        foreach (Measurement m in converted.Measurements)
                            InsertMeasurement(connection, id, m);     // 25 calls
                    }

                    if (++done % 25 == 0 || done == ids.Count)
                        progress.Report(done);
                }
            }
        }

        private static RawResult ReadOne(SqlConnection connection, int id)
        {
            using (var command = new SqlCommand(Sql.ReadOneRaw, connection))
            {
                command.Parameters.Add("@id", SqlDbType.Int).Value = id;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                        throw new InvalidOperationException("Result " + id + " disappeared during the export.");
                    return RawReader.Read(reader);
                }
            }
        }

        private static bool AlreadyExported(SqlConnection connection, RawResult raw)
        {
            using (var command = new SqlCommand(Sql.CountSameResult, connection))
            {
                AddKey(command, raw);
                return (int)command.ExecuteScalar() > 0;
            }
        }

        private static void InsertResult(SqlConnection connection, RawResult raw)
        {
            using (var command = new SqlCommand(Sql.InsertResult, connection))
            {
                command.Parameters.Add("@id", SqlDbType.Int).Value = raw.Id;
                AddKey(command, raw);
                command.ExecuteNonQuery();
            }
        }

        private static void InsertMeasurement(SqlConnection connection, int resultId, Measurement m)
        {
            using (var command = new SqlCommand(Sql.InsertMeasurement, connection))
            {
                command.Parameters.Add("@id", SqlDbType.Int).Value = resultId;
                command.Parameters.Add("@position", SqlDbType.Int).Value = m.Position;
                command.Parameters.Add("@name", SqlDbType.NVarChar, 40).Value = m.Name;
                SqlParameter value = command.Parameters.Add("@value", SqlDbType.Decimal);
                value.Precision = 9;
                value.Scale = 3;
                value.Value = m.Value;
                command.ExecuteNonQuery();
            }
        }

        private static void AddKey(SqlCommand command, RawResult raw)
        {
            command.Parameters.Add("@serial", SqlDbType.NVarChar, 40).Value = raw.SerialNumber;
            command.Parameters.Add("@station", SqlDbType.NVarChar, 40).Value = raw.Station;
            command.Parameters.Add("@recorded", SqlDbType.DateTime2).Value = raw.RecordedAt;
        }
    }
}
