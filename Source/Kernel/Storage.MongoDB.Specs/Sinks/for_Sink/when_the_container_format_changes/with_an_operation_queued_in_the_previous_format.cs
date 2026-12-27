// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class with_an_operation_queued_in_the_previous_format : given.a_sink_choosing_its_time_mode
{
    ExpandoObject? _found;
    FailedPartition[] _failures = [];

    async Task Because()
    {
        await _sink.BeginBulk();
        await _sink.ApplyChanges(_firstKey, Changes(1), 1UL);
        ContainerBecomesText();
        await _sink.ApplyChanges(_secondKey, Changes(2), 2UL);
        _found = await _sink.FindOrDefault(_firstKey);
        _failures = (await _sink.EndBulk()).ToArray();
    }

    [Fact] void should_send_only_the_operation_queued_as_text() => _batches.Single().Operations.Length.ShouldEqual(1);
    [Fact] void should_send_it_as_text() => (_batches[0].Options?.BypassDocumentValidation ?? false).ShouldBeTrue();
    [Fact] void should_report_the_partition_that_was_not_sent() => _failures.Single().EventSourceId.ShouldEqual(_firstKey);
    [Fact] void should_report_a_known_outcome() => _failures.Single().OutcomeUnknown.ShouldBeFalse();
    [Fact] void should_not_answer_from_the_cache_of_the_previous_format() => _found.ShouldBeNull();
}
