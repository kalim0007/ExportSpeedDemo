using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace ExportSpeedDemo.Checks
{
    /// <summary>Small checks that need no database and no test framework. Exit code 0 means all passed.</summary>
    internal static class Program
    {
        private static int _failed;

        private static int Main()
        {
            Check("Parser reads names, order and values", () =>
            {
                ConvertedResult r = PayloadParser.Convert(Raw("Torque01=12.345;Angle02=30.100;"));
                Equal(2, r.Measurements.Count);
                Equal("Angle02", r.Measurements[1].Name);
                Equal(2, r.Measurements[1].Position);
                Equal(12.345m, r.Measurements[0].Value);
            });

            Check("Parser works with Belgian number settings", () =>
            {
                CultureInfo before = Thread.CurrentThread.CurrentCulture;
                Thread.CurrentThread.CurrentCulture = new CultureInfo("nl-BE");
                try { Equal(12.345m, PayloadParser.Convert(Raw("Torque01=12.345")).Measurements[0].Value); }
                finally { Thread.CurrentThread.CurrentCulture = before; }
            });

            Check("Parser rejects broken data and names the result", () =>
            {
                Exception e = Throws<FormatException>(() => PayloadParser.Convert(Raw("Torque01=abc")));
                True(e.Message.Contains("7"));
            });

            Check("Sample data is repeatable and has the promised duplicates", () =>
            {
                List<RawResult> a = SampleData.Create(500).ToList(), b = SampleData.Create(500).ToList();
                True(a.Select(x => x.Payload).SequenceEqual(b.Select(x => x.Payload)));
                Equal(10, a.Count - a.Select(x => x.SerialNumber).Distinct().Count());
                True(a.All(x => PayloadParser.Convert(x).Measurements.Count == SampleData.MeasurementsPerResult));
            });

            Check("Pipeline handles every item exactly once, in parallel", () =>
            {
                var seen = new ConcurrentBag<int>();
                int running = 0, most = 0;
                BatchPipeline.Run(Enumerable.Range(1, 1003), 50, 4, (batch, stop) =>
                {
                    int now = Interlocked.Increment(ref running);
                    lock (seen) most = Math.Max(most, now);
                    Thread.Sleep(10);
                    batch.ForEach(seen.Add);
                    Interlocked.Decrement(ref running);
                }, CancellationToken.None);
                True(seen.OrderBy(x => x).SequenceEqual(Enumerable.Range(1, 1003)));
                True(most > 1 && most <= 4);
            });

            Check("Pipeline passes on the original error and does not hang", () =>
            {
                Exception e = Throws<InvalidOperationException>(() => BatchPipeline.Run(Enumerable.Range(1, 100000), 10, 4,
                    (batch, stop) => { if (batch.Contains(95)) throw new FormatException("bad row"); }, CancellationToken.None));
                True(e.InnerException is FormatException);
            });

            Check("Pipeline passes on a reading error", () =>
            {
                Exception e = Throws<InvalidOperationException>(() =>
                    BatchPipeline.Run(FailsAfter(30), 10, 2, (batch, stop) => { }, CancellationToken.None));
                True(e.InnerException is DataException);
            });

            Check("Pipeline stops when the user cancels", () =>
            {
                using (var cancel = new CancellationTokenSource())
                    Throws<OperationCanceledException>(() => BatchPipeline.Run(Enumerable.Range(1, 100000), 10, 4,
                        (batch, stop) => cancel.Cancel(), cancel.Token));
            });

            Check("Retry repeats temporary errors only", () =>
            {
                int calls = 0;
                Retry.Run(() => { if (++calls < 3) throw new TimeoutException(); }, e => e is TimeoutException, CancellationToken.None, 4, 1);
                Equal(3, calls);

                calls = 0;
                Throws<FormatException>(() => Retry.Run(() => { calls++; throw new FormatException(); },
                    e => e is TimeoutException, CancellationToken.None, 4, 1));
                Equal(1, calls);
            });

            Check("Retry gives up after the last attempt", () =>
            {
                int calls = 0;
                Throws<TimeoutException>(() => Retry.Run(() => { calls++; throw new TimeoutException(); }, e => true, CancellationToken.None, 4, 1));
                Equal(4, calls);
            });

            Check("Bulk tables hold every measurement", () =>
            {
                List<ConvertedResult> batch = SampleData.Create(40).Select(PayloadParser.Convert).ToList();
                Equal(40, FastExporter.ToResultTable(batch).Rows.Count);
                Equal(40 * SampleData.MeasurementsPerResult, FastExporter.ToMeasurementTable(batch).Rows.Count);
            });

            Console.WriteLine(_failed == 0 ? "All checks passed." : _failed + " check(s) FAILED.");
            return _failed == 0 ? 0 : 1;
        }

        private static RawResult Raw(string payload)
        {
            return new RawResult { Id = 7, SerialNumber = "DEMO-7", Station = "Station 1", Payload = payload };
        }

        private static IEnumerable<int> FailsAfter(int count)
        {
            for (int i = 0; i < count; i++)
                yield return i;
            throw new DataException("connection lost");
        }

        private static void Check(string name, Action check)
        {
            try { check(); Console.WriteLine("ok    " + name); }
            catch (Exception e) { _failed++; Console.WriteLine("FAIL  " + name + ": " + e.Message); }
        }

        private static void True(bool value) { if (!value) throw new Exception("expected true"); }

        private static void Equal<T>(T expected, T actual)
        {
            if (!Equals(expected, actual)) throw new Exception("expected " + expected + " but got " + actual);
        }

        private static Exception Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T e) { return e; }
            throw new Exception("expected " + typeof(T).Name);
        }
    }
}
