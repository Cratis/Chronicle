// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_BoundedEventCursor;

public class when_the_inner_cursor_returns_an_empty_batch : given.a_cursor_over_batches
{
    protected override int Bound => 2;

    protected override IReadOnlyList<AppendedEvent[]> Batches => [Events(), Events(0, 1)];

    bool _moved;

    async Task Because() => _moved = await _cursor.MoveNext();

    [Fact] void should_move() => _moved.ShouldBeTrue();
    [Fact] void should_hand_out_the_events_after_it() => Joined(Numbers(_cursor.Current)).ShouldEqual("0, 1");
}
