// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.EventSequences.Migrations;
using Cratis.Chronicle.Observation.Reactors.Kernel;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.Migrations;

/// <summary>
/// Reactor that observes <see cref="EventTypeGenerationAdded"/> system events and starts
/// a backfill only when none is outstanding that can cover the new generation.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="storage">The storage holding outstanding jobs.</param>
/// <param name="logger">The <see cref="ILogger{EventTypeGenerationMigrationReactor}"/> for logging.</param>
[Reactor(eventSequence: WellKnownEventSequences.System, systemEventStoreOnly: false, defaultNamespaceOnly: true)]
public class EventTypeGenerationMigrationReactor(IGrainFactory grainFactory, IStorage storage, ILogger<EventTypeGenerationMigrationReactor> logger) : Reactor
{
    /// <summary>
    /// Starts a migration job for the new generation unless an outstanding job will cover it.
    /// </summary>
    /// <param name="event">The event containing the event type and new generation information.</param>
    /// <param name="context">The <see cref="EventContext"/> of the system event.</param>
    /// <returns>Awaitable task.</returns>
    public async Task EventTypeGenerationAdded(EventTypeGenerationAdded @event, EventContext context)
    {
        var lookup = await storage.GetEventStore(context.EventStore).GetNamespace(context.Namespace).Jobs.GetOutstandingGenerationBackfills(@event.EventTypeId);
        var outstanding = lookup.Match(jobs => jobs, exception => throw new OutstandingGenerationBackfillsCouldNotBeRead(@event.EventTypeId, exception));
        var existing = outstanding.FirstOrDefault(job => job.Status is not JobStatus.Removing);
        if (existing is not null)
        {
            logger.BackfillAlreadyOutstanding(@event.EventTypeId, @event.Generation, context.EventStore, existing.Id, existing.Status);
            return;
        }

        logger.StartingMigrationJob(@event.EventTypeId, @event.Generation, context.EventStore);

        var jobsManager = grainFactory.GetJobsManager(context.EventStore, context.Namespace);
        await jobsManager.Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(
            new BackfillEventTypeGenerationsRequest(@event.EventTypeId));
    }
}
