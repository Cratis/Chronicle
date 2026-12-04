// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Bounds token requests even when the provider does not honor cancellation.
/// </summary>
static class TokenRequests
{
    /// <summary>
    /// Waits for the provider without creating a timer for a result it already has.
    /// </summary>
    /// <param name="operation">The request to the provider.</param>
    /// <param name="timeout">The maximum wait.</param>
    /// <param name="timeProvider">The clock for the timeout.</param>
    /// <param name="cancellationToken">Cancellation of the caller's wait.</param>
    /// <param name="allowToStart">Optional real-time grace for a request just moved off the caller's thread, given before the timeout is armed.</param>
    /// <returns>The token, if available.</returns>
    internal static async Task<string?> WaitWithin(
        Func<CancellationToken, Task<string?>> operation,
        TimeSpan timeout,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        Func<Task, Task>? allowToStart = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cancellation = new CancellationTokenSource();
        Task<string?>? request = null;
        try
        {
            request = operation(cancellation.Token);
            if (allowToStart is not null)
            {
                await allowToStart(request).ConfigureAwait(false);

                // The grace is not cancellable; a caller cancelled meanwhile must not get a result.
                cancellationToken.ThrowIfCancellationRequested();
            }

            return request.IsCompleted
                ? await request.ConfigureAwait(false)
                : await request.WaitAsync(timeout > TimeSpan.Zero ? timeout : TimeSpan.Zero, timeProvider, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (request is { IsCompleted: false })
            {
                // Neither the request nor its cancellation callbacks are allowed to delay the caller any further.
                Abandon(request, cancellation);
                cancellation = null;
            }
            else
            {
                _ = request?.Exception;
            }

            cancellation?.Dispose();
        }
    }

    static void Abandon(Task request, CancellationTokenSource cancellation)
    {
        _ = Task.WhenAll(request, cancellation.CancelAsync()).ContinueWith(
            completed =>
            {
                // Observe late failures and keep the source alive until both the request and its callbacks finish.
                _ = completed.Exception;
                cancellation.Dispose();
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
