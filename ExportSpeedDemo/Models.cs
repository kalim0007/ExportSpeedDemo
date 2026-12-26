using System;
using System.Collections.Generic;

namespace ExportSpeedDemo
{
    /// <summary>One row as the old system stored it: all measurements packed in one text field.</summary>
    public sealed class RawResult
    {
        public int Id;
        public string SerialNumber;
        public string Station;
        public DateTime RecordedAt;
        public string Payload;
    }

    /// <summary>One measurement, unpacked and ready for reporting.</summary>
    public sealed class Measurement
    {
        public int Position;
        public string Name;
        public decimal Value;
    }

    /// <summary>A raw result after conversion.</summary>
    public sealed class ConvertedResult
    {
        public RawResult Source;
        public List<Measurement> Measurements;
    }
}
