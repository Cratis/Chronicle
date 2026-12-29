// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class with_two_writes_in_a_known_format : given.a_sink_choosing_its_time_mode
{
    void Establish() => Holds(Primary, TimeOfDayFormat.Text);

    async Task Because()
    {
        await _sink.BeginBulk();
        await _sink.ApplyChanges(_firstKey, Changes(1), 1UL);
        await _sink.ApplyChanges(_secondKey, Changes(2), 2UL);
        await _sink.EndBulk();
    }

    [Fact] void should_ask_the_server_for_the_format_once() => _lookups.Count.ShouldEqual(1);
    [Fact] void should_write_one_batch() => _batches.Count.ShouldEqual(1);
}
