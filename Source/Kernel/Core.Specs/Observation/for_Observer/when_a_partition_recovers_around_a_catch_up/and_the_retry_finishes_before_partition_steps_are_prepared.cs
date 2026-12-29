// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>The partition has recovered before the job enumerates the keys for its steps.</summary>
public class and_the_retry_finishes_before_partition_steps_are_prepared : given.a_failing_partition_during_a_catch_up_walk
{
    Key[] _scheduled;

    /// <summary>Only the healthy partition needs a step from the job's start.</summary>
    [Fact]
    public void should_prepare_a_step_only_for_the_other_partition() => _scheduled.ShouldEqual(new Key[] { (Key)"other" });

    async Task Because()
    {
        Append(12UL, "other");
        await _observer.CatchUp();
        await RetrySucceeds();
        var (job, request) = _walks.Single();
        var events = new an_in_memory_event_sequence();
        foreach (var appended in _log)
        {
            events.Append(appended.Context.SequenceNumber.Value, appended.Context.EventSourceId.Value);
        }

        var run = new a_catch_up_job_run();
        await run.InitializeAsync();
        _scheduled = [.. (await run.Prepare(_observer, job, request, events)).Select(_ => _.Partition)];
    }
}
