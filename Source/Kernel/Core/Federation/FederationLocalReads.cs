// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Waits for local reads without leaving faults or resources behind when a read outlives its caller.
/// </summary>
internal static class FederationLocalReads
{
    internal static Task<T> Within<T>(
        Task<T> read,
        TimeProvider timeProvider,
        CancellationToken cancellationToken = default,
        Action<T>? onLateResult = null) =>
        AwaitRead(read, read.WaitAsync(FederationConsumerTiming.LocalReadTimeout, timeProvider, cancellationToken), cancellationToken, onLateResult);

    internal static Task<T> UntilCancelled<T>(Task<T> read, CancellationToken cancellationToken) =>
        AwaitRead(read, read.WaitAsync(cancellationToken), cancellationToken, null);

    internal static async IAsyncEnumerable<IEnumerable<AppendedEvent>> ReadBatches(
        Func<CancellationToken, Task<IEventCursor>> open,
        TimeSpan limit,
        TimeProvider timeProvider)
    {
        var cancellation = new CancellationTokenSource();
        var abandoned = false;
        IEventCursor? cursor = null;
        try
        {
            cursor = await Read(open(cancellation.Token), static completed =>
            {
                if (completed.IsCompletedSuccessfully)
                {
                    completed.Result.Dispose();
                }
            });
            var dispose = cursor.Dispose;
            while (await Read(cursor.MoveNext(), _ => dispose()))
            {
                yield return cursor.Current;
            }
        }
        finally
        {
            if (!abandoned)
            {
                using (cancellation)
                {
                    cursor?.Dispose();
                }
            }
        }

        async Task<T> Read<T>(Task<T> read, Action<Task<T>> cleanup)
        {
            try
            {
                return await read.WaitAsync(limit, timeProvider);
            }
            catch (TimeoutException timeout) when (IsWaitTimeout(timeout, read))
            {
                // A cancelled MoveNext can return false. Abandon the wait before cancelling it so false cannot mean caught up.
                abandoned = true;
                ObserveLateFault(FinishAbandonedCursorRead(cancellation, read, cleanup));
                throw;
            }
        }
    }

    internal static void ObserveLateFault(Task task) =>
        _ = task.ContinueWith(
            static faulted => _ = faulted.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    static async Task<T> AwaitRead<T>(Task<T> read, Task<T> wait, CancellationToken cancellationToken, Action<T>? onLateResult)
    {
        try
        {
            return await wait;
        }
        catch (TimeoutException timeout) when (IsWaitTimeout(timeout, read))
        {
            ObserveAbandonedRead(read, onLateResult);
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ObserveAbandonedRead(read, onLateResult);
            throw;
        }
    }

    static bool IsWaitTimeout(TimeoutException timeout, Task read) => !ReferenceEquals(timeout, read.Exception?.InnerException);

    static void ObserveAbandonedRead<T>(Task<T> read, Action<T>? onLateResult) =>
        ObserveLateFault(onLateResult is null ? read : FinishAbandonedRead(read, onLateResult));

    static async Task FinishAbandonedRead<T>(Task<T> read, Action<T> onLateResult) => onLateResult(await read);

    static async Task FinishAbandonedCursorRead<T>(CancellationTokenSource cancellation, Task<T> read, Action<Task<T>> cleanup)
    {
        using (cancellation)
        {
            try
            {
                await Task.WhenAll(cancellation.CancelAsync(), read);
            }
            finally
            {
                cleanup(read);
            }
        }
    }
}
