// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationMigrationReactor;

public class and_a_legacy_migration_for_the_type_is_outstanding : given.a_reactor
{
    void Establish()
    {
        var jobId = JobId.New();
        _outstanding = [new JobState { Id = jobId, Status = JobStatus.Stopped, Request = new MigrateExistingEventsForTypeRequest(_event.EventTypeId) }];
        _steps = [new MigrateExistingEventsForTypeStepState { Id = new(jobId, JobStepId.New()), Status = JobStepStatus.Stopped, ScanClosed = false }];
    }

    async Task Because() => await _reactor.EventTypeGenerationAdded(_event, _context);

    [Fact] async Task should_not_start_a_backfill() =>
        await _jobsManager.DidNotReceiveWithAnyArgs().Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(default!);
}
