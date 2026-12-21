// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.Migrations;

/// <summary>
/// Looks up outstanding generation backfills for an event type.
/// </summary>
internal static class OutstandingGenerationBackfills
{
    /// <summary>
    /// Gets outstanding generation backfills, preserving lookup failures. Do not use
    /// the jobs manager's GetJobs here, because it turns lookup failures into empty results.
    /// </summary>
    /// <param name="jobStorage">The namespace's job storage.</param>
    /// <param name="eventTypeId">The type being backfilled.</param>
    /// <returns>The matching jobs or the lookup failure.</returns>
    internal static async Task<Catch<IImmutableList<JobState>>> GetOutstandingGenerationBackfills(this IJobStorage jobStorage, EventTypeId eventTypeId)
    {
        var lookup = await jobStorage.GetOutstandingJobs();
        return lookup.Match<Catch<IImmutableList<JobState>>>(
            jobs => jobs.Where(job =>
                (job.Request is BackfillEventTypeGenerationsRequest backfill && backfill.EventTypeId == eventTypeId) ||
                (job.Request is MigrateExistingEventsForTypeRequest legacy && legacy.EventTypeId == eventTypeId)).ToImmutableList(),
            exception => exception);
    }
}
