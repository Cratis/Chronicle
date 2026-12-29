// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.for_Observers.when_a_delivery_outlasts_the_subscriber_timeout.and_the_client_stops;

[Collection(ChronicleCollection.Name)]
public class while_a_reactor_handles_an_event(ChronicleFixture fixture)
    : given.a_delivery_in_progress(fixture, SubscriberTimeouts.StoppingReactorStore, gate => new WorkReactor(gate))
{
    Task Because() => StopTheClientAndStartItsSuccessor();

    [Fact(Skip = RequiresOutOfProcess, SkipType = typeof(given.a_delivery_in_progress), SkipUnless = nameof(IsOutOfProcess))]
    void should_deliver_the_event_again_without_a_failed_partition()
    {
        _failedPartitions.ShouldBeEmpty();
        _isDeliveredAgain.ShouldBeTrue();
    }
}
