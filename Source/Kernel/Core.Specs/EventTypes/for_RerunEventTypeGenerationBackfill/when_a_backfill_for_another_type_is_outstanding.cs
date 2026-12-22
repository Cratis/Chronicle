// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.EventSequences.Migrations;

namespace Cratis.Chronicle.EventTypes.for_RerunEventTypeGenerationBackfill;

public class when_a_backfill_for_another_type_is_outstanding : given.a_rerun_command
{
    void Establish() => _outstanding = ImmutableList.Create(new JobState { Status = JobStatus.Running, Request = new BackfillEventTypeGenerationsRequest("other-type") });

    async Task Because() => _result = await _scenario.Execute(new("store", "ns", _typeId));

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_start_the_backfill() => _request.EventTypeId.ShouldEqual(_typeId);
}
