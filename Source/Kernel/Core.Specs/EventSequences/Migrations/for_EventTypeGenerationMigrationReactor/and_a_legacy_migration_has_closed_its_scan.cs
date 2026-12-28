// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor;

public class and_a_legacy_migration_has_closed_its_scan : given.a_reactor
{
    void Establish()
    {
        var jobId = JobId.New();
        _outstanding = [new JobState { Id = jobId, Status = JobStatus.Running, Request = new MigrateExistingEventsForTypeRequest(_event.EventTypeId) }];
        _steps = [new MigrateExistingEventsForTypeStepState { ScanClosed = true }];
    }

    async Task Because() => await _reactor.EventTypeGenerationAdded(_event, _context);

    [Fact] async Task should_start_a_backfill() =>
        await _jobsManager.Received(1).Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(new(_event.EventTypeId));
}
