// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_service_fails : given.a_sink
{
    IEnumerable<Storage.Sinks.FailedPartition> _failures;

    void Establish() => _transport.Failure = new ExternalServiceCallFailed(Service, "PutCustomer", "503 Service Unavailable");

    async Task Because() => _failures = await _sink.ApplyChanges("customer-1", Fold("Ada", 36, 5), 5);

    [Fact] void should_fail_the_partition() => _failures.Count().ShouldEqual(1);
    [Fact] void should_fail_for_the_key() => _failures.Single().EventSourceId.Value.ToString().ShouldEqual("customer-1");
    [Fact] void should_say_why() => _failures.Single().Reason.ShouldContain("503");
}
