// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors.for_ReactorDeliveryShutdown.when_disposing;

public class and_a_running_delivery_is_near_its_deadline : given.a_shutdown
{
    void Establish() => StartHandling(TimeSpan.FromSeconds(5));

    void Because() => Stop();

    [Fact] void should_stop_waiting_a_second_before_the_deadline() => _waitLimit.ShouldEqual(TimeSpan.FromSeconds(4));
}
