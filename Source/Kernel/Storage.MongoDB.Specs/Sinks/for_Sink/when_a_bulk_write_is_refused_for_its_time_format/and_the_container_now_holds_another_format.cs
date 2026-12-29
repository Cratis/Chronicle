// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_bulk_write_is_refused_for_its_time_format;

public class and_the_container_now_holds_another_format : given.a_sink_with_a_refused_bulk_write
{
    FailedPartition[] _failures = [];
    int _attemptsForTheRefusedBatch;

    async Task Because()
    {
        await QueueOperations();

        // Waiting for in-flight batches from within one would never finish.
        _failures = (await _sink.EndBulk().WaitAsync(TimeSpan.FromSeconds(10))).ToArray();
        _attemptsForTheRefusedBatch = _attempts.Count;

        await _sink.BeginBulk();
        await _sink.ApplyChanges(_firstKey, Changes(6), 6UL);
        await _sink.EndBulk().WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact] void should_report_the_refused_and_remaining_partitions_from_their_earliest_change() => Described(_failures).ShouldEqual(["second:2", "third:3"]);
    [Fact] void should_report_a_known_outcome() => _failures.Any(failure => failure.OutcomeUnknown).ShouldBeFalse();
    [Fact] void should_name_both_formats() => (_failures[0].Reason.Contains(nameof(TimeOfDayFormat.Text), StringComparison.Ordinal) && _failures[0].Reason.Contains(nameof(TimeOfDayFormat.Date), StringComparison.Ordinal)).ShouldBeTrue();
    [Fact] void should_not_send_the_batch_again() => _attemptsForTheRefusedBatch.ShouldEqual(1);
    [Fact] void should_write_the_next_operation_in_the_new_format() => _attempts[^1].Options!.BypassDocumentValidation.ShouldEqual(true);
}
