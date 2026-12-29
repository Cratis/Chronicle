// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_state_goes_to_two_services : given.a_sink_for_two_services
{
    IEnumerable<Storage.Sinks.FailedPartition> _failures;

    async Task Because() => _failures = await _sink.ApplyChanges("customer-1", Fold("Ada", 36, 5), 5);

    [Fact] void should_not_fail() => _failures.ShouldBeEmpty();
    [Fact] void should_write_the_first_service_before_the_second() => _log.Where(_ => _.EndsWith("PutCustomer")).ShouldContainOnly("directory:PutCustomer", "mailbox:PutCustomer");
    [Fact] void should_write_the_first_service_first() => _log.IndexOf("directory:PutCustomer").ShouldBeLessThan(_log.IndexOf("mailbox:PutCustomer"));
    [Fact] void should_not_share_the_idempotency_key_between_the_services() => _transport.Upserts.Single().Call.IdempotencyKey.ShouldNotEqual(_second.Upserts.Single().Call.IdempotencyKey);
}
