// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

public abstract class and_both_deliver_the_first_event_of_a_partition<THarness> : given.two_writers_on_one_partition<THarness>
    where THarness : ISqlSinkHarness, new()
{
    SinkWriteResult _first;
    SinkWriteResult _second;
    int _count;
    ulong _position;

    async Task Because()
    {
        (_first, _second) = await Overlap((11UL, 11), (11UL, 12), freshPartition: true);
        _count = await CurrentCount();
        _position = await StoredPosition();
    }

    [Fact] public void should_supersede_exactly_one_writer() => (_first.IsSuperseded != _second.IsSuperseded).ShouldBeTrue();
    [Fact] public void should_keep_the_winners_value() => _count.ShouldEqual(_first.IsSuperseded ? 12 : 11);
    [Fact] public void should_record_the_events_position() => _position.ShouldEqual(11UL);
}
