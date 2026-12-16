// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_bounded_replay_deferral_is_retried : given.a_webhook_observer_with_an_overdue_deferral
{
    static readonly ReplayEpoch _epoch = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000008"));

    async Task Establish()
    {
        var now = DateTimeOffset.UtcNow;
        var again = new PartitionDeferral(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now.AddMinutes(-2), now.AddMinutes(-1), new(43));
        await _observer.PartitionDeferred("partition", again, _failure.Id, _deferral.Id, _epoch, (EventSequenceNumber)50UL);
    }

    async Task Because() => await Remind();

    [Fact] void should_start_the_retry_with_the_replay_and_its_bound() => _jobsManager.Received().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Is<RetryFailedPartitionRequest>(request => request.ReplayEpoch == _epoch && request.ReplayUpTo == (EventSequenceNumber)50UL));
}
