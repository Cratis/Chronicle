// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_service_has_no_state_yet : given.a_sink
{
    IEnumerable<Storage.Sinks.FailedPartition> _failures;

    async Task Because() => _failures = await _sink.ApplyChanges("customer-1", Fold("Ada", 36, 5), 5);

    [Fact] void should_not_fail() => _failures.ShouldBeEmpty();
    [Fact] void should_read_the_state_back_first() => _transport.Calls.First().Operation.ShouldEqual("GetCustomer");
    [Fact] void should_upsert_once() => _transport.Upserts.Count().ShouldEqual(1);
    [Fact] void should_upsert_the_key() => _transport.Upserts.Single().Key.ShouldEqual("customer-1");
    [Fact] void should_send_the_read_model_properties() => _transport.Stored["customer-1"].ToJsonString().ShouldEqual("{\"Name\":\"Ada\",\"Age\":36}");
    [Fact] void should_carry_an_idempotency_key() => _transport.Upserts.Single().Call.IdempotencyKey.ShouldNotBeEmpty();
    [Fact] void should_carry_the_correlation_id() => _transport.Upserts.Single().Call.CorrelationId.ShouldEqual("00000000-0000-0000-0000-000000000001");
    [Fact] void should_make_the_call_for_the_event_store() => _transport.Upserts.Single().Call.EventStore.Value.ShouldEqual(Store);
}
