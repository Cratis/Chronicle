// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_second_service_fails : given.a_sink_for_two_services
{
    IEnumerable<Storage.Sinks.FailedPartition> _failures;

    void Establish() => _second.Failure = new ExternalServiceCallFailed("MailboxApi", "PutCustomer", "500");

    async Task Because() => _failures = await _sink.ApplyChanges("customer-1", Fold("Ada", 36, 5), 5);

    [Fact] void should_fail_the_partition() => _failures.Count().ShouldEqual(1);
    [Fact] void should_have_written_the_first_service() => _transport.Stored.ContainsKey("customer-1").ShouldBeTrue();
}
