// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors.for_ReactorDeliveryShutdown.when_disposing;

public class and_less_than_a_second_is_left : given.a_shutdown
{
    void Establish() => StartHandling(TimeSpan.FromMilliseconds(500));

    void Because() => Stop();

    [Fact] void should_not_wait() => _waitLimit.ShouldEqual(TimeSpan.Zero);
}
