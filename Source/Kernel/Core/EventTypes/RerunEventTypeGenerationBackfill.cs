// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Chronicle.Grpc;

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Starts the add-only generation backfill again for one event type in one namespace.
/// </summary>
/// <remarks>
/// The run re-scans every event of the type in every event sequence of that namespace. Events that already
/// hold every registered generation are skipped. The returned <see cref="JobId"/> can be followed, stopped or resumed
/// with the existing Jobs operations.
/// </remarks>
/// <param name="EventStore">The event store holding the event type.</param>
/// <param name="Namespace">The namespace whose event sequences are backfilled.</param>
/// <param name="EventTypeId">The event type to backfill.</param>
[Command]
[Cratis.Arc.Authorization.Authorize(Policy = Security.WellKnownAuthorizationPolicies.Administrator)]
[BelongsTo(WellKnownServices.EventTypes)]
public record RerunEventTypeGenerationBackfill(EventStoreName EventStore, EventStoreNamespaceName Namespace, EventTypeId EventTypeId)
{
    /// <summary>
    /// Starts the existing durable backfill job for the event type.
    /// </summary>
    /// <param name="grainFactory">The factory for the namespace's jobs manager.</param>
    /// <returns>The identifier of the started job.</returns>
    /// <exception cref="EventTypeGenerationBackfillCouldNotBeStarted">The durable job could not be started.</exception>
    public async Task<JobId> Handle(IGrainFactory grainFactory)
    {
        var result = await grainFactory.GetJobsManager(EventStore, Namespace)
            .Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(new BackfillEventTypeGenerationsRequest(EventTypeId));
        return result.Match(id => id, error => throw new EventTypeGenerationBackfillCouldNotBeStarted(EventTypeId, error));
    }
}
