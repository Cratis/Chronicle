// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class and_another_server_replaced_the_container_while_an_operation_was_queued : given.a_sink_choosing_its_time_mode
{
    FailedPartition[] _failures = [];

    protected override TimeOfDayFormat Requested => TimeOfDayFormat.Text;

    void Establish() => Holds(Primary, TimeOfDayFormat.Date);

    async Task Because()
    {
        await _sink.BeginBulk();
        await _sink.ApplyChanges(_firstKey, Changes(1), 1UL);

        // Nothing tells this sink about it, so it still knows the container as one of dates.
        Holds(Primary, TimeOfDayFormat.Text);
        _failures = (await _sink.EndBulk()).ToArray();
    }

    [Fact] void should_not_send_the_operation() => _batches.ShouldBeEmpty();
    [Fact] void should_report_its_partition() => _failures.Single().EventSourceId.ShouldEqual(_firstKey);
    [Fact] void should_report_a_known_outcome() => _failures.Single().OutcomeUnknown.ShouldBeFalse();
}
