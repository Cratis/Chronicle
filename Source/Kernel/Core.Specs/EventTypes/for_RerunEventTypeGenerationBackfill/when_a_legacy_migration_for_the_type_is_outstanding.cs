// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.EventSequences.Migrations;

namespace Cratis.Chronicle.EventTypes.for_RerunEventTypeGenerationBackfill;

public class when_a_legacy_migration_for_the_type_is_outstanding : given.a_rerun_command
{
    void Establish() => _outstanding = ImmutableList.Create(new JobState { Status = JobStatus.Stopped, Request = new MigrateExistingEventsForTypeRequest(_typeId) });

    async Task Because() => _result = await _scenario.Execute(new("store", "ns", _typeId));

    [Fact] void should_reject_the_command() => _result.IsValid.ShouldBeFalse();
    [Fact] async Task should_not_start_a_job() => await _jobs.DidNotReceiveWithAnyArgs().Start<IBackfillEventTypeGenerations, BackfillEventTypeGenerationsRequest>(default!);
}
