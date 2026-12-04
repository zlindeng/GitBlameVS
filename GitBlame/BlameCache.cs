using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics.CodeAnalysis;

namespace GitBlameForVs.GitBlame
{
    public class BlameCache
    {
        private readonly ConcurrentDictionary<string, Dictionary<int, BlameEntry>> _wholeFileBlameByFilePath = new();

        private readonly Dictionary<string, Task<PrefetchResult>> _prefetchTasks = new();
        private readonly object _prefetchTasksLock = new();
        private readonly CancellationTokenSource _lifetimeCancellationSource = new();

        public async Task<BlameEntry?> GetOrFetchAsync(
            string filePath,
            int lineNumber,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_wholeFileBlameByFilePath.TryGetValue(filePath, out var blameByLineNumber))
                return blameByLineNumber.TryGetValue(lineNumber, out var cachedBlame) ? cachedBlame : null;

            var prefetchTask = GetPrefetchTaskAsync(filePath);
            var prefetchResult = await AwaitWithCancellationAsync(prefetchTask, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            if (prefetchResult.Error != null)
            {
                lock (_prefetchTasksLock)
                {
                    if (_prefetchTasks.TryGetValue(filePath, out var currentTask) &&
                        ReferenceEquals(currentTask, prefetchTask))
                    {
                        _prefetchTasks.Remove(filePath);
                    }
                }

                ExceptionDispatchInfo.Capture(prefetchResult.Error).Throw();
            }

            if (prefetchResult.BlameByLineNumber != null)
            {
                _wholeFileBlameByFilePath[filePath] = prefetchResult.BlameByLineNumber;
                return prefetchResult.BlameByLineNumber.TryGetValue(lineNumber, out var prefetchedBlame)
                    ? prefetchedBlame
                    : null;
            }

            return await Git.GetBlameAsync(filePath, lineNumber, cancellationToken)
                .ConfigureAwait(false);
        }

        private Task<PrefetchResult> GetPrefetchTaskAsync(string filePath)
        {
            lock (_prefetchTasksLock)
            {
                if (_prefetchTasks.TryGetValue(filePath, out var prefetchTask))
                    return prefetchTask;

                prefetchTask = PrefetchFileAsync(filePath);
                _prefetchTasks[filePath] = prefetchTask;
                return prefetchTask;
            }
        }

        private async Task<PrefetchResult> PrefetchFileAsync(string filePath)
        {
            try
            {
                var blameByLineNumber = await Git.GetBlameForWholeFileAsync(
                    filePath,
                    _lifetimeCancellationSource.Token);
                return new PrefetchResult(blameByLineNumber, null);
            }
            catch (Exception error)
            {
                return new PrefetchResult(null, error);
            }
        }

        public void CancelPendingWork()
        {
            _lifetimeCancellationSource.Cancel();
        }

        [SuppressMessage(
            "Usage",
            "VSTHRD003",
            Justification = "The shared prefetch task performs process I/O without capturing the UI context.")]
        private static async Task<T> AwaitWithCancellationAsync<T>(
            Task<T> task,
            CancellationToken cancellationToken)
        {
            if (task.IsCompleted)
                return await task.ConfigureAwait(false);

            var cancellationSource = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(() => cancellationSource.TrySetResult(true)))
            {
                var completedTask = await Task.WhenAny(task, cancellationSource.Task).ConfigureAwait(false);
                if (completedTask != task)
                    throw new OperationCanceledException(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return await task.ConfigureAwait(false);
        }

        private sealed class PrefetchResult
        {
            public PrefetchResult(Dictionary<int, BlameEntry>? blameByLineNumber, Exception? error)
            {
                BlameByLineNumber = blameByLineNumber;
                Error = error;
            }

            public Dictionary<int, BlameEntry>? BlameByLineNumber { get; }
            public Exception? Error { get; }
        }

        public void InvalidateFile(string filePath)
        {
            _wholeFileBlameByFilePath.TryRemove(filePath, out _);
            lock (_prefetchTasksLock)
                _prefetchTasks.Remove(filePath);
        }
    }
}
