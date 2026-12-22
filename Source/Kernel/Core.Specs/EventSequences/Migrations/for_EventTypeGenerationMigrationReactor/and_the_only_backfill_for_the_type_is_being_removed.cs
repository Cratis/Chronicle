// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor;

public class and_the_only_backfill_for_the_type_is_being_removed : given.a_reactor
{
    void Establish() => _outstanding = [new JobState { Status = JobStatus.Removing, Request = new BackfillEventTypeGenerationsRequest(_event.EventTypeId) }];

    async Task Because() => await _reactor.EventTypeGenerationAdded(_event, _context);

    [Fact] async Task should_start_a_backfill_for_the_type() =>
        await _jobsManager.Received(1).Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(new BackfillEventTypeGenerationsRequest(_event.EventTypeId));
}
