// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_partition_after_the_cursor_was_rewound : given.an_observer_with_metrics
{
    void Establish() => _stateStorage.State = _stateStorage.State with
    {
        LastHandledEventSequenceNumber = 50UL,
        NextEventSequenceNumber = 45UL
    };

    async Task Because() => await _observer.ReplayPartition("partition");

    [Fact] void should_claim_to_resume_from_the_cursor() => _stateStorage.State.PartitionClaims.Single().ResumePosition.ShouldEqual((EventSequenceNumber)45UL);
}
