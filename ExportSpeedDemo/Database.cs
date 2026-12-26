using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ExportSpeedDemo
{
    /// <summary>Creates and reads the demo tables. Only ever touches its own database.</summary>
    public sealed class Database
    {
        public const string Name = "ExportSpeedDemo";
        private const int TimeoutSeconds = 300;

        private readonly string _serverConnection;
        private readonly string _demoConnection;

        public Database(string connectionString)
        {
            // Whatever database the user typed, the demo always works in its own one.
            var builder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
            _serverConnection = builder.ConnectionString;
            builder.InitialCatalog = Name;
            _demoConnection = builder.ConnectionString;
        }

        public SqlConnection Open()
        {
            var connection = new SqlConnection(_demoConnection);
            try
            {
                connection.Open();
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        public static void Execute(SqlConnection connection, SqlTransaction transaction, string sql)
        {
            using (var command = new SqlCommand(sql, connection, transaction))
            {
                command.CommandTimeout = TimeoutSeconds;
                command.ExecuteNonQuery();
            }
        }

        public void CreateWithSampleData(int count)
        {
            using (var server = new SqlConnection(_serverConnection))
            {
                server.Open();
                Execute(server, null, Sql.CreateDatabase);
            }

            using (var connection = Open())
            {
                foreach (string statement in Sql.CreateTables)
                    Execute(connection, null, statement);

                var table = new DataTable();
                table.Columns.Add("Id", typeof(int));
                table.Columns.Add("SerialNumber", typeof(string));
                table.Columns.Add("Station", typeof(string));
                table.Columns.Add("RecordedAt", typeof(DateTime));
                table.Columns.Add("Payload", typeof(string));
                foreach (RawResult row in SampleData.Create(count))
                    table.Rows.Add(row.Id, row.SerialNumber, row.Station, row.RecordedAt, row.Payload);

                using (var bulk = new SqlBulkCopy(connection))
                {
                    bulk.DestinationTableName = "dbo.RawResult";
                    bulk.BulkCopyTimeout = TimeoutSeconds;
                    bulk.WriteToServer(table);
                }
            }
        }

        public void ClearReportTables()
        {
            using (var connection = Open())
                foreach (string statement in Sql.ClearReportTables)
                    Execute(connection, null, statement);
        }

        public int CountRawResults()
        {
            using (var connection = Open())
            using (var command = new SqlCommand("SELECT COUNT(*) FROM dbo.RawResult", connection))
                return (int)command.ExecuteScalar();
        }

        /// <summary>
        /// A fingerprint of everything in the report tables. Two exports with the same
        /// fingerprint produced exactly the same data.
        /// </summary>
        public string Fingerprint(out int results, out int measurements)
        {
            using (var connection = Open())
            using (var sha = SHA256.Create())
            {
                results = HashRows(connection, sha, Sql.ReadReportResults);
                measurements = HashRows(connection, sha, Sql.ReadReportMeasurements);
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "");
            }
        }

        private static int HashRows(SqlConnection connection, HashAlgorithm sha, string sql)
        {
            int rows = 0;
            using (var command = new SqlCommand(sql, connection) { CommandTimeout = TimeoutSeconds })
            using (var reader = command.ExecuteReader())
            {
                var values = new object[reader.FieldCount];
                while (reader.Read())
                {
                    reader.GetValues(values);
                    var line = new StringBuilder();
                    foreach (object value in values)
                        line.Append(System.Convert.ToString(value, CultureInfo.InvariantCulture)).Append('|');
                    byte[] bytes = Encoding.UTF8.GetBytes(line.Append('\n').ToString());
                    sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
                    rows++;
                }
            }
            return rows;
        }
    }
}
