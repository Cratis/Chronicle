// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_the_last_attempt_timed_out : given.a_reducer_partition_whose_replay_can_report_again
{
    readonly DeliveryFenceContext _fence = new(DateTimeOffset.UtcNow.AddMinutes(1), []);

    void Establish()
    {
        Failure.LastAttempt.Kind = FailureKind.Timeout;
        Failure.LastAttempt.DeliveryFence = _fence;
    }

    async Task Because() => await StartLaterReplay(replacesReadModel: false);

    [Fact] void should_record_the_start() => ReplayStartMarks.ShouldEqual(1);
    [Fact] void should_keep_the_hold_of_the_delivery_that_timed_out() => Failure.LastAttempt.DeliveryFence.ShouldEqual(_fence);
}
