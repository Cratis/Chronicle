// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor;

public class and_an_outstanding_backfill_has_failed_with_an_open_scan : given.a_reactor
{
    void Establish()
    {
        var jobId = JobId.New();
        _outstanding = [new JobState { Id = jobId, Status = JobStatus.Running, Request = new BackfillEventTypeGenerationsRequest(_event.EventTypeId) }];
        _steps = [new BackfillEventTypeGenerationsStepState { Id = new(jobId, JobStepId.New()), Status = JobStepStatus.Failed, ScanClosed = false }];
    }

    async Task Because() => await _reactor.EventTypeGenerationAdded(_event, _context);

    [Fact] async Task should_start_a_backfill() =>
        await _jobsManager.Received(1).Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(new(_event.EventTypeId));
}
