// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors.for_ReactorDeliveryShutdown.when_disposing;

public class and_a_delivery_has_no_deadline : given.a_shutdown
{
    void Establish() => StartHandling(null);

    void Because() => Stop();

    [Fact] void should_wait_up_to_five_seconds() => _waitLimit.ShouldEqual(TimeSpan.FromSeconds(5));
}
