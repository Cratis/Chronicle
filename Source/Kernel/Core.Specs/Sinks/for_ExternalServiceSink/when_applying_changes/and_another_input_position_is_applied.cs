// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_another_input_position_is_applied : given.a_sink
{
    async Task Because()
    {
        await _sink.ApplyChanges("customer-1", Fold("Ada", 36, 5), 5);
        await _sink.ApplyChanges("customer-1", Fold("Ada", 37, 6), 6);
    }

    [Fact] void should_use_another_idempotency_key() => _transport.Upserts.Select(_ => _.Call.IdempotencyKey).Distinct().Count().ShouldEqual(2);
}
