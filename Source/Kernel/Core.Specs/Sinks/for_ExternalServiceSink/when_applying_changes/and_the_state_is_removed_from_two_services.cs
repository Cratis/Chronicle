// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_state_is_removed_from_two_services : given.a_sink_for_two_services
{
    IEnumerable<Storage.Sinks.FailedPartition> _failures;

    void Establish()
    {
        _transport.Stored["customer-1"] = new JsonObject { ["Name"] = "Ada", ["Age"] = 36 };
        _second.Stored["customer-1"] = new JsonObject { ["Name"] = "Ada", ["Age"] = 36 };
    }

    async Task Because()
    {
        var changeset = Fold("Ada", 36, 5);
        changeset.Remove();
        _failures = await _sink.ApplyChanges("customer-1", changeset, 5);
    }

    [Fact] void should_not_fail() => _failures.ShouldBeEmpty();
    [Fact] void should_remove_the_last_service_first() => _log.ShouldEqual(["mailbox:DeleteCustomer", "directory:DeleteCustomer"]);
}
