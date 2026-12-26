using System;
using System.Data.SqlClient;
using System.Linq;
using System.Threading;

namespace ExportSpeedDemo
{
    /// <summary>Runs work again after a temporary database error, with a longer wait each time.</summary>
    public static class Retry
    {
        // -2 = timeout, 1205 = deadlock victim, 1222 = lock timeout, the rest = lost or refused connection
        private static readonly int[] TemporaryErrors = { -2, 1205, 1222, 53, 64, 233, 10053, 10054, 10060 };

        public static bool IsTemporary(Exception error)
        {
            var sql = error as SqlException;
            return sql != null && sql.Errors.Cast<SqlError>().Any(e => TemporaryErrors.Contains(e.Number));
        }

        public static void Run(Action work, Func<Exception, bool> isTemporary, CancellationToken cancel,
            int maxAttempts = 4, int firstWaitMs = 200)
        {
            for (int attempt = 1; ; attempt++)
            {
                cancel.ThrowIfCancellationRequested();
                try
                {
                    work();
                    return;
                }
                catch (Exception error) when (attempt < maxAttempts && isTemporary(error))
                {
                    // 200 ms, 400 ms, 800 ms. Stops waiting at once if the user cancels.
                    cancel.WaitHandle.WaitOne(firstWaitMs << (attempt - 1));
                }
            }
        }
    }
}
