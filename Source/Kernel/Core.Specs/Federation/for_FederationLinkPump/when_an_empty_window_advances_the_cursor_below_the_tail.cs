// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_an_empty_window_advances_the_cursor_below_the_tail : given.a_link_pump
{
    TimeSpan? _delay;

    void Establish() => _pull.Enqueue(given.FakePull.Batch("remote", 10, 50));

    async Task Because() => _delay = await _pump.Step(default);

    [Fact] void should_continue_without_waiting() => _delay.ShouldEqual(TimeSpan.Zero);
}
