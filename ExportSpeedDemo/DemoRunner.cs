using System;
using System.Diagnostics;
using System.Threading;

namespace ExportSpeedDemo
{
    public sealed class DemoOutcome
    {
        public int RawResults;
        public int ReportResults;
        public int ReportMeasurements;
        public double SlowSeconds;
        public double FastSeconds;
        public bool SameData;

        public double TimesFaster
        {
            get { return SlowSeconds / Math.Max(FastSeconds, 0.001); }
        }
    }

    /// <summary>Runs both exports on the same data and checks that they give the same result.</summary>
    public sealed class DemoRunner
    {
        private readonly Database _database;

        public DemoRunner(string connectionString)
        {
            _database = new Database(connectionString);
        }

        public DemoOutcome Run(int count, Action<string> log, IProgress<int> slowProgress, IProgress<int> fastProgress,
            Action<double> slowFinished, CancellationToken cancel)
        {
            var outcome = new DemoOutcome();

            log("Creating " + count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " invented results...");
            _database.CreateWithSampleData(count);
            outcome.RawResults = _database.CountRawResults();

            log("Before: one result and one row at a time...");
            var watch = Stopwatch.StartNew();
            new SlowExporter(_database).Run(slowProgress, cancel);
            outcome.SlowSeconds = watch.Elapsed.TotalSeconds;
            slowFinished(outcome.SlowSeconds);

            int slowResults, slowMeasurements;
            string slowFingerprint = _database.Fingerprint(out slowResults, out slowMeasurements);
            _database.ClearReportTables();

            log("After: parallel batches with bulk insert...");
            watch.Restart();
            new FastExporter(_database).Run(fastProgress, cancel);
            outcome.FastSeconds = watch.Elapsed.TotalSeconds;

            log("Comparing both outputs...");
            string fastFingerprint = _database.Fingerprint(out outcome.ReportResults, out outcome.ReportMeasurements);
            outcome.SameData = slowFingerprint == fastFingerprint;
            return outcome;
        }
    }
}
