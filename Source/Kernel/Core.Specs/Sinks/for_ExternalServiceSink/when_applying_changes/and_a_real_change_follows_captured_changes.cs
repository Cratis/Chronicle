// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_a_real_change_follows_captured_changes : given.a_sink
{
    List<IEnumerable<Storage.Sinks.FailedPartition>> _results;

    async Task Because()
    {
        _results = [];
        for (var i = 0; i < ExternalServiceEchoBreaker.Threshold - 1; i++)
        {
            _results.Add(await _sink.ApplyChanges("customer-1", Fold("Ada", 30 + i, (ulong)(5 + i), CapturedFrom(Service)), (ulong)(5 + i)));
        }

        // Somebody changes the customer for real, and it is not caused by a capture.
        _results.Add(await _sink.ApplyChanges("customer-1", Fold("Ada", 90, 50), 50));
        for (var i = 0; i < ExternalServiceEchoBreaker.Threshold - 1; i++)
        {
            _results.Add(await _sink.ApplyChanges("customer-1", Fold("Ada", 60 + i, (ulong)(60 + i), CapturedFrom(Service)), (ulong)(60 + i)));
        }
    }

    [Fact] void should_not_park_the_partition() => _results.TrueForAll(_ => !_.Any()).ShouldBeTrue();
}
