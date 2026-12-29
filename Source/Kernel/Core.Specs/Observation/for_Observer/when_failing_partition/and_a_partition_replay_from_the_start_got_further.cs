// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

public class and_a_partition_replay_from_the_start_got_further : given.a_partition_replay_of_a_failed_partition
{
    Task Because() => ReportReplayFailure();

    [Fact] void should_resume_where_the_replay_failed() => _failedPartitionsState.Partitions.Single().EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(3));
}
