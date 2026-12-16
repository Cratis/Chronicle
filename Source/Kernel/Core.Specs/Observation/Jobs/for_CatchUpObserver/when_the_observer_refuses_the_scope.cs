// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver;

public class when_the_observer_refuses_the_scope : given.a_catch_up_observer_job
{
    void Establish()
    {
        _request = _request with { OwnershipEpoch = 3 };
        _observer.RegisterCatchingUpPartitions(_jobId, 3, Arg.Any<IEnumerable<Key>>(), true, true).Returns(false);
    }

    Task Because() => StartAndLetTheStepsCome();

    [Fact] void should_not_begin_delivery() => _catchupServiceClient.ReceivedCalls().ShouldBeEmpty();
}
