// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_service_holds_another_state : given.a_sink
{
    IEnumerable<Storage.Sinks.FailedPartition> _failures;

    void Establish() => _transport.Stored["customer-1"] = new JsonObject { ["Name"] = "Ada", ["Age"] = 35 };

    async Task Because() => _failures = await _sink.ApplyChanges("customer-1", Fold("Ada", 36, 5), 5);

    [Fact] void should_not_fail() => _failures.ShouldBeEmpty();
    [Fact] void should_upsert_once() => _transport.Upserts.Count().ShouldEqual(1);
    [Fact] void should_replace_the_state() => _transport.Stored["customer-1"]["Age"]!.GetValue<int>().ShouldEqual(36);
}
