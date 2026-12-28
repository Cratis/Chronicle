// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_writes_keep_coming_back_as_captured_changes : given.a_sink
{
    List<IEnumerable<Storage.Sinks.FailedPartition>> _results;

    async Task Because()
    {
        _results = [];

        // Every write changes what the capture reads, and that comes back as a change of the same key.
        for (var i = 0; i < ExternalServiceEchoBreaker.Threshold + 2; i++)
        {
            _results.Add(await _sink.ApplyChanges("customer-1", Fold("Ada", 30 + i, (ulong)(5 + i), CapturedFrom(Service)), (ulong)(5 + i)));
        }
    }

    [Fact] void should_write_until_the_breaker_trips() => _transport.Upserts.Count().ShouldEqual(ExternalServiceEchoBreaker.Threshold);
    [Fact] void should_park_the_partition_when_the_breaker_trips() => _results[ExternalServiceEchoBreaker.Threshold].Single().Reason.ShouldContain("circuit breaker");
    [Fact] void should_keep_it_parked() => _results.Last().Count().ShouldEqual(1);
}
