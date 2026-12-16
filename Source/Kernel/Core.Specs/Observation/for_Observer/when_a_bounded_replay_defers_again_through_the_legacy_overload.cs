// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_bounded_replay_defers_again_through_the_legacy_overload : given.a_webhook_observer_with_an_overdue_deferral
{
    static readonly ReplayEpoch _epoch = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000009"));
    PartitionDeferral _second;
    PartitionDeferral _third;

    async Task Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _second = new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now.AddMinutes(-2), now.AddMinutes(-1), new(43));
        _third = new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now.AddMinutes(-2), now.AddMinutes(-1), new(44));
        await _observer.PartitionDeferred("partition", _second, _failure.Id, _deferral.Id, _epoch, (EventSequenceNumber)50UL);
    }

    async Task Because()
    {
        await _observer.PartitionDeferred("partition", _third, _failure.Id, _second.Id, _epoch);
        await Remind();
    }

    [Fact] void should_keep_the_bound_of_the_same_replay() => _jobsManager.Received().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Is<RetryFailedPartitionRequest>(request => request.ReplayEpoch == _epoch && request.ReplayUpTo == (EventSequenceNumber)50UL));
}
