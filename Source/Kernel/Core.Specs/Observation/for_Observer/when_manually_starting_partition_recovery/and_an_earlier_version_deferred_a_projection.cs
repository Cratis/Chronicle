// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_an_earlier_version_deferred_a_projection : given.failures_from_an_earlier_version
{
    void Establish()
    {
        GivenObserver(ObserverType.Projection);
        var now = DateTimeOffset.UtcNow;
        _failure.Deferral = new(Guid.NewGuid(), PartitionDeferralReason.RetryAfter, now, now.AddHours(1), 60UL);
    }

    async Task Because() => await _observer.TryStartRecoverJobForFailedPartition(Partition);

    [Fact] void should_start_from_the_deferred_position() => _started.FromSequenceNumber.ShouldEqual((EventSequenceNumber)60UL);
}
