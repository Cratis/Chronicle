// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors.for_ReactorDeliveryShutdown.when_disposing;

public class and_a_deadline_has_already_passed : given.a_shutdown
{
    void Establish()
    {
        StartHandling(TimeSpan.FromSeconds(2));
        _clock.Advance(TimeSpan.FromSeconds(2));
    }

    void Because() => Stop();

    [Fact] void should_wait_up_to_five_seconds() => _waitLimit.ShouldEqual(TimeSpan.FromSeconds(5));
}
