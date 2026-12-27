// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_leaving_a_replay;

public class and_the_read_model_holds_another_format : given.a_sink_choosing_its_time_mode
{
    FailedPartition[] _failures = [];

    protected override TimeOfDayFormat Requested => TimeOfDayFormat.Text;

    async Task Establish()
    {
        Holds(Primary, TimeOfDayFormat.Text);
        Holds(Shadow, TimeOfDayFormat.Date);
        _collections.ResumeValidatedReplay();
        await _sink.BeginBulk();
        await _sink.ApplyChanges(_firstKey, Changes(1), 1UL);
    }

    async Task Because() => _failures = (await _sink.LeavePromotedReplay()).ToArray();

    [Fact] void should_not_send_what_was_held_back() => _batches.ShouldBeEmpty();
    [Fact] void should_report_its_partition() => _failures.Single().EventSourceId.ShouldEqual(_firstKey);
    [Fact] void should_report_the_event_to_retry_from() => _failures.Single().EventSequenceNumber.Value.ShouldEqual(1UL);
}
