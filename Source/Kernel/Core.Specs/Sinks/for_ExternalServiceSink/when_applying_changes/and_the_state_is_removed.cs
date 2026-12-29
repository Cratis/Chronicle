// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_state_is_removed : given.a_sink
{
    IEnumerable<Storage.Sinks.FailedPartition> _failures;

    void Establish() => _transport.Stored["customer-1"] = new JsonObject { ["Name"] = "Ada", ["Age"] = 36 };

    async Task Because()
    {
        var changeset = Fold("Ada", 36, 5);
        changeset.Remove();
        _failures = await _sink.ApplyChanges("customer-1", changeset, 5);
    }

    [Fact] void should_not_fail() => _failures.ShouldBeEmpty();
    [Fact] void should_call_the_remove_operation() => _transport.Calls.Single().Operation.ShouldEqual("DeleteCustomer");
    [Fact] void should_remove_the_instance() => _transport.Stored.ShouldBeEmpty();
    [Fact] void should_carry_an_idempotency_key() => _transport.Calls.Single().Call.IdempotencyKey.ShouldNotBeEmpty();
}
