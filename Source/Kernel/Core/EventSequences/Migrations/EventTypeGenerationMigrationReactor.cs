// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.EventSequences.Migrations;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation.Reactors.Kernel;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.Migrations;

/// <summary>
/// Reactor that observes <see cref="EventTypeGenerationAdded"/> system events in the default namespace
/// and starts backfills across the event store's namespaces.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="storage">The storage holding outstanding jobs.</param>
/// <param name="logger">The <see cref="ILogger{EventTypeGenerationMigrationReactor}"/> for logging.</param>
[Reactor(eventSequence: WellKnownEventSequences.System, systemEventStoreOnly: false, defaultNamespaceOnly: true)]
public class EventTypeGenerationMigrationReactor(IGrainFactory grainFactory, IStorage storage, ILogger<EventTypeGenerationMigrationReactor> logger) : Reactor
{
    /// <summary>
    /// Starts a backfill for the new generation in each namespace unless an outstanding job in that namespace will cover it.
    /// </summary>
    /// <param name="event">The event containing the event type and new generation information.</param>
    /// <param name="context">The <see cref="EventContext"/> of the system event.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="OutstandingGenerationBackfillsCouldNotBeRead">An outstanding job lookup failed in one or more namespaces.</exception>
    public async Task EventTypeGenerationAdded(EventTypeGenerationAdded @event, EventContext context)
    {
        var store = storage.GetEventStore(context.EventStore);
        var namespaces = await grainFactory.GetGrain<INamespaces>(context.EventStore.Value).GetAll();
        Exception? firstLookupFailure = null;
        foreach (var @namespace in new[] { EventStoreNamespaceName.Default }.Union(namespaces))
        {
            var lookup = await store.GetNamespace(@namespace).Jobs.GetOutstandingGenerationBackfills(@event.EventTypeId);
            if (!lookup.TryGetResult(out var outstanding))
            {
                lookup.TryGetException(out var exception);
                firstLookupFailure ??= exception;
                continue;
            }

            var existing = outstanding.FirstOrDefault(job => job.Status is not JobStatus.Removing);
            if (existing is not null)
            {
                logger.BackfillAlreadyOutstanding(@event.EventTypeId, @event.Generation, context.EventStore, existing.Id, existing.Status);
                continue;
            }

            logger.StartingMigrationJob(@event.EventTypeId, @event.Generation, context.EventStore, @namespace);

            var jobsManager = grainFactory.GetJobsManager(context.EventStore, @namespace);
            var started = await jobsManager.Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(
                new BackfillEventTypeGenerationsRequest(@event.EventTypeId));
            if (started.TryGetError(out var error))
            {
                logger.BackfillCouldNotBeStarted(@event.EventTypeId, @event.Generation, context.EventStore, @namespace, error);
            }
        }

        if (firstLookupFailure is not null)
        {
            throw new OutstandingGenerationBackfillsCouldNotBeRead(@event.EventTypeId, firstLookupFailure);
        }
    }
}
