// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

public class and_a_deferral_resumes_after_an_unhandled_event : given.a_deferred_partition
{
    void Establish() => _deferral = _deferral with { ResumeFrom = 3UL };

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_the_deferral_from_the_first_unhandled_event() =>
        _observer.Received(1).PartitionDeferred((Key)"module", Arg.Is<PartitionDeferral>(deferral => deferral.ResumeFrom == (EventSequenceNumber)1UL));
}
