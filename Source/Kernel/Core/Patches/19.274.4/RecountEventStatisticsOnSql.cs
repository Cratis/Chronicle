// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Choreography.Patching;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Kernel;
using Cratis.Chronicle.Statistics;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Patches;

/// <summary>
/// Recounts the event statistics of event stores on SQL storage once, so the totals include the events handled before the upgrade.
/// </summary>
/// <remarks>
/// <para>
/// Before the statistics were fixed for SQL, the statistics observer moved its checkpoint past every event while the count was
/// not stored under the column SQL expects. Kernel projections are not rewindable, so the corrected definition does not start a
/// replay, and the observer continues from that checkpoint. The events before it are never counted.
/// </para>
/// <para>
/// The patch replays only the statistics observer of each namespace. A SQL replay writes to a shadow table that it empties first,
/// and swaps in when it is done, so the rebuilt totals cannot include an event twice and queries keep the previous totals until
/// the swap. MongoDB counted correctly and is left alone. The corrected definition is registered first, because patches run before
/// the kernel projections are registered and a replay would otherwise rebuild with the stored definition of the previous release.
/// </para>
/// </remarks>
/// <param name="storage"><see cref="IStorage"/> for accessing storage.</param>
/// <param name="kernelProjections"><see cref="IKernelProjections"/> for registering the kernel projections.</param>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for getting grains.</param>
/// <param name="options">The <see cref="ChronicleOptions"/>.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
public class RecountEventStatisticsOnSql(
    IStorage storage,
    IKernelProjections kernelProjections,
    IGrainFactory grainFactory,
    IOptions<ChronicleOptions> options,
    ILogger<RecountEventStatisticsOnSql> logger) : ICanApplyPatch
{
    static readonly ObserverId _statisticsObserver = WellKnownKernelProjections.IdentifierFor(
        typeof(EventTypeStatisticsProjection).GetCustomAttribute<KernelProjectionAttribute>()!.Id).Value;

    /// <inheritdoc/>
    public SemanticVersion Version => new(19, 274, 4);

    /// <inheritdoc/>
    public async Task Up()
    {
        if (KernelProjectionSinks.ForStorage(options.Value.Storage.Type) != WellKnownSinkTypes.SQL)
        {
            logger.SkippingStorageThatCountedCorrectly(options.Value.Storage.Type);
            return;
        }

        logger.StartingPatch();
        var failures = new List<EventStatisticsRecountFailure>();
        foreach (var eventStore in await storage.GetEventStores())
        {
            await RecountEventStore(eventStore, failures);
        }

        if (failures.Count > 0)
        {
            throw new EventStatisticsRecountNotStarted(failures);
        }

        logger.PatchCompleted();
    }

    async Task RecountEventStore(EventStoreName eventStore, List<EventStatisticsRecountFailure> failures)
    {
        try
        {
            await kernelProjections.DiscoverAndRegister(eventStore);
            var definitions = storage.GetEventStore(eventStore).Observers;
            if (!await definitions.Has(_statisticsObserver))
            {
                logger.NoStatisticsObserver(eventStore);
                return;
            }

            var eventSequenceId = (await definitions.Get(_statisticsObserver)).EventSequenceId;
            foreach (var namespaceName in await grainFactory.GetGrain<INamespaces>(eventStore).GetAll())
            {
                await RecountNamespace(eventStore, namespaceName, eventSequenceId, failures);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.FailedRecountingEventStore(eventStore, exception);
            failures.Add(new(eventStore, null, exception.Message));
        }
    }

    async Task RecountNamespace(EventStoreName eventStore, EventStoreNamespaceName namespaceName, EventSequenceId eventSequenceId, List<EventStatisticsRecountFailure> failures)
    {
        try
        {
            // Reading without provisioning keeps a namespace that never ran the observer from getting one it has nothing to recount for.
            var states = await storage.GetEventStore(eventStore).GetNamespace(namespaceName).Observers.GetAllWithoutProvisioning();
            if (!states.Any(state => state.Identifier == _statisticsObserver))
            {
                logger.NoStatisticsObserverState(eventStore, namespaceName);
                return;
            }

            var key = new ObserverKey(_statisticsObserver, eventStore, namespaceName, eventSequenceId);
            logger.RecountingEventStatistics(eventStore, namespaceName);
            await grainFactory.GetGrain<IObserver>(key).Replay();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.FailedRecountingNamespace(eventStore, namespaceName, exception);
            failures.Add(new(eventStore, namespaceName, exception.Message));
        }
    }
}
