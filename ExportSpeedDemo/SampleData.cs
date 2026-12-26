using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ExportSpeedDemo
{
    /// <summary>Invents production results. Nothing here comes from a real system.</summary>
    public static class SampleData
    {
        public const int MeasurementsPerResult = 25;

        /// <summary>Every 50th row repeats the row before it, like a machine that sent a result twice.</summary>
        public const int DuplicateEvery = 50;

        public static IEnumerable<RawResult> Create(int count)
        {
            var random = new Random(12345); // fixed seed: every run gets the same data
            var start = new DateTime(2026, 1, 1, 6, 0, 0);
            RawResult previous = null;

            for (int id = 1; id <= count; id++)
            {
                RawResult row;
                if (id % DuplicateEvery == 0 && previous != null)
                {
                    row = new RawResult
                    {
                        SerialNumber = previous.SerialNumber,
                        Station = previous.Station,
                        RecordedAt = previous.RecordedAt,
                        Payload = previous.Payload
                    };
                }
                else
                {
                    row = new RawResult
                    {
                        SerialNumber = "DEMO-" + id.ToString("D7", CultureInfo.InvariantCulture),
                        Station = "Station " + (id % 8 + 1),
                        RecordedAt = start.AddSeconds(id * 45),
                        Payload = CreatePayload(random)
                    };
                }

                row.Id = id;
                previous = row;
                yield return row;
            }
        }

        private static string CreatePayload(Random random)
        {
            var text = new StringBuilder();
            for (int i = 1; i <= MeasurementsPerResult; i++)
            {
                decimal value = random.Next(1000, 90000) / 1000m;
                text.Append(i % 2 == 0 ? "Angle" : "Torque").Append(i.ToString("D2", CultureInfo.InvariantCulture))
                    .Append('=').Append(value.ToString("0.000", CultureInfo.InvariantCulture)).Append(';');
            }
            return text.ToString();
        }
    }
}
