using System;
using System.Collections.Generic;
using System.Globalization;

namespace ExportSpeedDemo
{
    /// <summary>Unpacks "Torque01=12.345;Angle01=30.100" into separate measurements.</summary>
    public static class PayloadParser
    {
        public static ConvertedResult Convert(RawResult raw)
        {
            var measurements = new List<Measurement>();
            string[] parts = raw.Payload.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < parts.Length; i++)
            {
                int equals = parts[i].IndexOf('=');
                decimal value;

                // InvariantCulture matters: on a Belgian PC the default decimal sign is a comma.
                if (equals <= 0 || !decimal.TryParse(parts[i].Substring(equals + 1), NumberStyles.Number,
                        CultureInfo.InvariantCulture, out value))
                {
                    throw new FormatException("Result " + raw.Id + " has an unreadable measurement: '" + parts[i] + "'");
                }

                measurements.Add(new Measurement
                {
                    Position = i + 1,
                    Name = parts[i].Substring(0, equals),
                    Value = value
                });
            }

            return new ConvertedResult { Source = raw, Measurements = measurements };
        }
    }
}
