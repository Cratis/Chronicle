// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class with_an_operation_queued_in_the_previous_format : given.a_sink_choosing_its_time_mode
{
    ExpandoObject? _found;

    async Task Because()
    {
        await _sink.BeginBulk();
        await _sink.ApplyChanges(_firstKey, Changes(1), 1UL);
        ContainerBecomesText();
        await _sink.ApplyChanges(_secondKey, Changes(2), 2UL);
        _found = await _sink.FindOrDefault(_firstKey);
        await _sink.EndBulk();
    }

    [Fact] void should_write_two_batches() => _batches.Count.ShouldEqual(2);
    [Fact] void should_write_each_batch_with_one_operation() => _batches.TrueForAll(_ => _.Operations.Length == 1).ShouldBeTrue();
    [Fact] void should_write_the_first_batch_as_dates() => (_batches[0].Options?.BypassDocumentValidation ?? false).ShouldBeFalse();
    [Fact] void should_write_the_second_batch_as_text() => (_batches[1].Options?.BypassDocumentValidation ?? false).ShouldBeTrue();
    [Fact] void should_not_answer_from_the_cache_of_the_previous_format() => _found.ShouldBeNull();
}
