// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_same_step_is_sent_again : given.a_sink
{
    async Task Because()
    {
        await _sink.ApplyChanges("customer-1", Fold("Ada", 36, 5), 5);

        // The service lost its state, and the step is redelivered.
        _transport.Stored.Clear();
        await _sink.ApplyChanges("customer-1", Fold("Ada", 36, 5), 5);
    }

    [Fact] void should_write_both_times() => _transport.Upserts.Count().ShouldEqual(2);
    [Fact] void should_use_the_same_idempotency_key() => _transport.Upserts.Select(_ => _.Call.IdempotencyKey).Distinct().Count().ShouldEqual(1);
}
