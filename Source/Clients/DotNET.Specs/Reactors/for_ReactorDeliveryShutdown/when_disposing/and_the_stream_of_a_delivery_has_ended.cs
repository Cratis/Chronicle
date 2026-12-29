// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors.for_ReactorDeliveryShutdown.when_disposing;

public class and_the_stream_of_a_delivery_has_ended : given.a_shutdown
{
    void Establish()
    {
        StartHandling(TimeSpan.FromSeconds(2), streamIsOpen: false);
        StartHandling(TimeSpan.FromSeconds(5));
    }

    void Because() => Stop();

    [Fact] void should_only_consider_the_deadline_of_the_delivery_on_the_open_stream() => _waitLimit.ShouldEqual(TimeSpan.FromSeconds(4));
}
