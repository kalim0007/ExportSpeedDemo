using System;
using System.Globalization;

namespace ExportSpeedDemo
{
    public static class OutcomeText
    {
        public static string Describe(DemoOutcome o)
        {
            CultureInfo en = CultureInfo.InvariantCulture;
            return string.Join(Environment.NewLine,
                string.Format(en, "Before: {0:0.00} s", o.SlowSeconds),
                string.Format(en, "After:  {0:0.00} s ({1:0.0} times faster)", o.FastSeconds, o.TimesFaster),
                string.Format(en, "Raw results: {0:N0}, exported: {1:N0}, duplicates skipped: {2:N0}, measurements: {3:N0}",
                    o.RawResults, o.ReportResults, o.RawResults - o.ReportResults, o.ReportMeasurements),
                o.SameData ? "Check: both versions produced exactly the same data." : "Check FAILED: the two outputs are different.");
        }
    }
}
