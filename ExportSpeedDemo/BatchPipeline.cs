using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ExportSpeedDemo
{
    /// <summary>
    /// Splits items into batches and handles several batches at the same time.
    /// If one batch fails, the others stop and the original error is passed on.
    /// </summary>
    public static class BatchPipeline
    {
        public static void Run<T>(IEnumerable<T> items, int batchSize, int workers,
            Action<List<T>, CancellationToken> handleBatch, CancellationToken cancel)
        {
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            // The limit keeps memory use flat: reading waits when the workers fall behind.
            using (var queue = new BlockingCollection<List<T>>(workers * 2))
            {
                Exception firstError = null;

                Task[] tasks = Enumerable.Range(0, workers).Select(_ => Task.Factory.StartNew(() =>
                {
                    try
                    {
                        foreach (List<T> batch in queue.GetConsumingEnumerable(stop.Token))
                            handleBatch(batch, stop.Token);
                    }
                    catch (Exception error)
                    {
                        if (!(error is OperationCanceledException))
                            Interlocked.CompareExchange(ref firstError, error, null);
                        stop.Cancel();
                    }
                }, TaskCreationOptions.LongRunning)).ToArray();

                Exception readError = null;
                try
                {
                    var batch = new List<T>(batchSize);
                    foreach (T item in items)
                    {
                        batch.Add(item);
                        if (batch.Count == batchSize)
                        {
                            queue.Add(batch, stop.Token);
                            batch = new List<T>(batchSize);
                        }
                    }
                    if (batch.Count > 0)
                        queue.Add(batch, stop.Token);
                }
                catch (Exception error)
                {
                    readError = error;
                    stop.Cancel();
                }
                finally
                {
                    queue.CompleteAdding();
                }

                Task.WaitAll(tasks);

                cancel.ThrowIfCancellationRequested();
                if (firstError != null)
                    throw new InvalidOperationException("A batch failed: " + firstError.Message, firstError);
                if (readError != null)
                    throw new InvalidOperationException("Reading failed: " + readError.Message, readError);
            }
        }
    }
}
