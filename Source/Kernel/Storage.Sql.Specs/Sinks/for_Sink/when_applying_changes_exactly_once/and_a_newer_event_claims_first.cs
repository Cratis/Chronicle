// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

public abstract class and_a_newer_event_claims_first<THarness> : given.two_writers_on_one_partition<THarness>
    where THarness : ISqlSinkHarness, new()
{
    SinkWriteResult _first;
    SinkWriteResult _second;
    int _count;
    ulong _position;

    async Task Because()
    {
        (_first, _second) = await Overlap((12UL, 12), (11UL, 11));
        _count = await CurrentCount();
        _position = await StoredPosition();
    }

    [Fact] public void should_apply_the_newer_event() => _first.IsSuperseded.ShouldBeFalse();
    [Fact] public void should_supersede_the_older_event() => _second.IsSuperseded.ShouldBeTrue();
    [Fact] public void should_keep_the_newer_value() => _count.ShouldEqual(12);
    [Fact] public void should_keep_the_newer_position() => _position.ShouldEqual(12UL);
}
