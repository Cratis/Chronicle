// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_an_empty_window_does_not_advance_the_cursor_below_the_tail : given.a_link_pump
{
    TimeSpan? _delay;

    void Establish() => _pull.Enqueue(given.FakePull.Batch("remote", 0, 50));

    async Task Because() => _delay = await _pump.Step(default);

    [Fact] void should_poll_so_it_cannot_spin() => _delay.ShouldEqual(_timing.PollInterval);
}
