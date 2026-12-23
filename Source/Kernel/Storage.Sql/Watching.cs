// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// A started listener for the table a live query reads, and the signal it sets.
/// </summary>
/// <param name="signal">The signal the listener sets when the table changes.</param>
/// <param name="notifier">The listener.</param>
/// <param name="options">The push options of the database.</param>
internal sealed class Watching(ChangeSignal signal, IDatabaseChangeNotifier notifier, LiveQueryPushOptions options) : IAsyncDisposable
{
    /// <summary>
    /// Gets the signal the listener sets when the table changes.
    /// </summary>
    public ChangeSignal Signal => signal;

    /// <summary>
    /// Starts listening for changes to the table a live query reads.
    /// </summary>
    /// <param name="push">What the live query needs to listen.</param>
    /// <param name="name">The bounded query name used in logs.</param>
    /// <param name="diagnostics">The logger for failures.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The started listener, or null when the live query can only poll.</returns>
    public static async Task<Watching?> Start(LiveQueryPush push, string name, LiveQueryDiagnostics diagnostics, CancellationToken cancellationToken)
    {
        try
        {
            if (await push.Resolve() is not { } table)
            {
                return null;
            }

            var signal = new ChangeSignal();

            // Owned by the returned Watching, which disposes it; disposed here when listening cannot start.
#pragma warning disable CA2000
            var notifier = new PostgreSqlChangeNotifier(table.ConnectionString, push.LoggerFactory.CreateLogger<PostgreSqlChangeNotifier>());
#pragma warning restore CA2000
            try
            {
                await notifier.StartListening(table.Table, table.Schema, [], signal.Set, cancellationToken);
            }
            catch
            {
                await notifier.DisposeAsync();
                throw;
            }

            return new Watching(signal, notifier, push.Options);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception error)
        {
            diagnostics.Logger.LiveQueryPushUnavailable(error, name);
            return null;
        }
    }

    /// <summary>
    /// Waits for the table to change, then for the minimum time between reads to have passed.
    /// </summary>
    /// <param name="pollingInterval">The polling interval of the database.</param>
    /// <param name="readStarted">The timestamp the last read started at.</param>
    /// <param name="timeProvider">The time provider for delays.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>True to read again, false when cancelled.</returns>
    public async Task<bool> WaitForChange(TimeSpan pollingInterval, long readStarted, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var safetyInterval = options.SafetyPollInterval > pollingInterval ? options.SafetyPollInterval : pollingInterval;
        try
        {
            await Signal.WaitForChange(safetyInterval, timeProvider, cancellationToken);
            var remaining = options.MinimumInterval - timeProvider.GetElapsedTime(readStarted);
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining, timeProvider, cancellationToken);
            }

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => notifier.DisposeAsync();
}
