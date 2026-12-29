// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.for_EventCursor;

public class when_moving_through_exactly_one_page : Specification
{
    EventCursor _cursor;
    bool _first;
    bool _second;

    void Establish() => _cursor = new([.. Enumerable.Range(0, 100).Select(number => AppendedEvent.EmptyWithEventSequenceNumber((ulong)number))]);

    async Task Because()
    {
        _first = await _cursor.MoveNext();
        _second = await _cursor.MoveNext();
    }

    void Destroy() => _cursor.Dispose();

    [Fact] void should_move_to_the_page() => _first.ShouldBeTrue();
    [Fact] void should_not_move_to_an_empty_page() => _second.ShouldBeFalse();
}
