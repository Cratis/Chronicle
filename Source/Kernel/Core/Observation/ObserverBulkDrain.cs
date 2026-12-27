// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Drains a local handler and records its failures best-effort within the shared stop budget.
/// </summary>
/// <param name="grainFactory">The grain factory for recording failed partitions.</param>
/// <param name="logger">The observer service logger.</param>
internal class ObserverBulkDrain(IGrainFactory grainFactory, ILogger<ObserverService> logger)
{
    /// <summary>
    /// Ends a window without allowing a driver or failure-recording delay to extend shutdown.
    /// </summary>
    /// <param name="observer">The observer whose window is open.</param>
    /// <param name="endBulk">The handler's bulk finalization operation.</param>
    /// <param name="cancellationToken">The shared stop deadline.</param>
    /// <returns>The bounded drain operation.</returns>
    internal Task Drain(ObserverDetails observer, Func<CancellationToken, Task<IEnumerable<FailedPartition>>> endBulk, CancellationToken cancellationToken) =>
        Drain(observer, async token => (await endBulk(token), null), cancellationToken);

    /// <summary>Drains a window within the stop budget, keeping the source of any failed writes.</summary>
    /// <param name="observer">The observer whose window is open.</param>
    /// <param name="endBulk">The finalization operation and failure return path.</param>
    /// <param name="cancellationToken">The shared stop deadline.</param>
    /// <returns>The bounded drain operation.</returns>
    internal async Task Drain(ObserverDetails observer, Func<CancellationToken, Task<(IEnumerable<FailedPartition> Failures, Action<IEnumerable<FailedPartition>>? ReturnFailures)>> endBulk, CancellationToken cancellationToken)
    {
        try
        {
            // Observe and log the sink's outcome even if it arrives after the bounded wait ends.
            // The observer may no longer be reachable then, so failure recording still uses only the remaining budget.
            await DrainAndRecord(observer, endBulk, cancellationToken).WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested)
        {
            logger.DrainFailed(exception, observer.Key);
        }
    }

    async Task DrainAndRecord(ObserverDetails observer, Func<CancellationToken, Task<(IEnumerable<FailedPartition> Failures, Action<IEnumerable<FailedPartition>>? ReturnFailures)>> endBulk, CancellationToken cancellationToken)
    {
        try
        {
            // Invoke even at an expired deadline, so the sink can cancel an already-running bulk write.
            var (failures, returnFailures) = await endBulk(cancellationToken);
            var endFailures = failures.ToArray();
            foreach (var failure in endFailures)
            {
                logger.DrainPartitionFailed(observer.Key, failure.EventSourceId, failure.EventSequenceNumber, failure.Reason);
            }

            if (endFailures.Length > 0 && (!cancellationToken.IsCancellationRequested || returnFailures is not null))
            {
                await ProjectionBulkFailures.Record(grainFactory, observer, endFailures, returnFailures, cancellationToken);
            }
        }
        catch (Exception exception)
        {
            logger.DrainFailed(exception, observer.Key);
        }
    }
}
