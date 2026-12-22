// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

public abstract class and_an_older_position_is_inserted_during_the_claim<THarness> : given.two_writers_on_one_partition<THarness>
    where THarness : ISqlSinkHarness, new()
{
    SinkWriteResult _first;
    SinkWriteResult _second;
    int _count;
    ulong _position;

    async Task Because()
    {
        (_first, _second) = await InsertBelowAnInFlightClaim();
        _count = await CurrentCount();
        _position = await StoredPosition();
    }

    [Fact] public void should_apply_the_older_event() => _second.IsSuperseded.ShouldBeFalse();
    [Fact] public void should_apply_the_newer_event() => _first.IsSuperseded.ShouldBeFalse();
    [Fact] public void should_keep_the_newer_value() => _count.ShouldEqual(12);
    [Fact] public void should_keep_the_newer_position() => _position.ShouldEqual(12UL);
}
