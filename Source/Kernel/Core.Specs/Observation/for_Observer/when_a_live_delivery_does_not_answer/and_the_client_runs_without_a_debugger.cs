// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_live_delivery_does_not_answer;

public class and_the_client_runs_without_a_debugger : given.a_client_observer_with_an_unanswered_live_delivery
{
    Task Because() => HandleTheDelivery();

    [Fact] void should_fail_the_partition_as_a_timeout() => _failedPartitionsState.Partitions.Single().LastAttempt.Kind.ShouldEqual(FailureKind.Timeout);

    [Fact] void should_not_hand_the_batch_to_catch_up() => CheckDidNotStartCatchupJob();
}
