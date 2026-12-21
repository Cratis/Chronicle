// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.EventTypes.for_RerunEventTypeGenerationBackfill;

public class when_rerunning_for_a_registered_type : given.a_rerun_command
{
    async Task Because() => _result = await _scenario.Execute(new("store", "ns", _typeId));

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_return_the_started_job_identifier() => ((CommandResult<JobId>)_result).Response.ShouldEqual(_jobId);
    [Fact] void should_start_the_backfill_for_the_event_type() => _request.EventTypeId.ShouldEqual(_typeId);
}
