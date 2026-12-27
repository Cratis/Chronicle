// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_bulk_write_is_refused_for_its_time_format;

public class and_the_container_holds_the_same_format : given.a_sink_with_a_refused_bulk_write
{
    FailedPartition[] _failures = [];

    protected override void WhenRefusing()
    {
    }

    async Task Because()
    {
        await QueueOperations();
        _failures = (await _sink.EndBulk().WaitAsync(TimeSpan.FromSeconds(10))).ToArray();
    }

    [Fact] void should_resume_after_the_refused_operation() => _attempts.Select(attempt => attempt.Operations).ShouldEqual([4, 1]);
    [Fact] void should_report_only_the_refused_partition() => Described(_failures).ShouldEqual(["second:2"]);
}
