// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_service_already_holds_the_state : given.a_sink
{
    IEnumerable<Storage.Sinks.FailedPartition> _failures;

    /// <summary>
    /// The service names the properties its own way, keeps a number as a decimal, and adds a property of its own.
    /// </summary>
    void Establish() => _transport.Stored["customer-1"] = new JsonObject { ["name"] = "Ada", ["age"] = 36.0, ["etag"] = "W/\"3\"" };

    async Task Because() => _failures = await _sink.ApplyChanges("customer-1", Fold("Ada", 36, 5), 5);

    [Fact] void should_not_fail() => _failures.ShouldBeEmpty();
    [Fact] void should_not_write_anything() => _transport.Upserts.ShouldBeEmpty();
}
