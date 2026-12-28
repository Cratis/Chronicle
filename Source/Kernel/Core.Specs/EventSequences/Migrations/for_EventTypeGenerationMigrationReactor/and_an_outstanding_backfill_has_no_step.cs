// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor;

public class and_an_outstanding_backfill_has_no_step : given.a_reactor
{
    void Establish() => _outstanding = [new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = new BackfillEventTypeGenerationsRequest(_event.EventTypeId) }];

    async Task Because() => await _reactor.EventTypeGenerationAdded(_event, _context);

    [Fact] async Task should_start_a_backfill() =>
        await _jobsManager.Received(1).Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(new(_event.EventTypeId));
}
