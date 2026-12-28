// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_captured_changes_come_from_another_service : given.a_sink
{
    List<IEnumerable<Storage.Sinks.FailedPartition>> _results;

    async Task Because()
    {
        _results = [];
        for (var i = 0; i < ExternalServiceEchoBreaker.Threshold + 2; i++)
        {
            _results.Add(await _sink.ApplyChanges("customer-1", Fold("Ada", 30 + i, (ulong)(5 + i), CapturedFrom("BillingApi")), (ulong)(5 + i)));
        }
    }

    [Fact] void should_not_park_the_partition() => _results.TrueForAll(_ => !_.Any()).ShouldBeTrue();
}
