// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Federation.for_FederationPullService.when_pulling;

public class and_the_grant_lets_the_event_type_carry_protected_data : given.a_pull_service
{
    FederatedEventBatch _batch;

    void Establish()
    {
        _grants.Add(GrantForCallerLimitedTo(null, ["customer-registered"]));
        RegisterEventType("customer-registered", EventTypeVisibility.Public, protectedData: true);
        RegisterEventType("other-protected", EventTypeVisibility.Public, protectedData: true);
        AppendAddressedTo("customer-registered", 0, null, "customer-1");
        AppendAddressedTo("other-protected", 1, null, "customer-1");
    }

    async Task Because() => _batch = await Pull();

    [Fact] void should_forward_the_opted_in_event() => _batch.Events.Select(_ => _.SequenceNumber).ShouldContainOnly(0UL);
    [Fact] void should_release_the_protected_values_for_the_subject() => _batch.Events.Single().Content.ShouldContain("released-for-customer-1");
    [Fact]
    void should_ask_the_producer_to_release_them() => _metadata.Received(1).Release(
        Arg.Any<EventStoreName>(),
        Arg.Any<EventStoreNamespaceName>(),
        Arg.Any<JsonSchema>(),
        "customer-1",
        Arg.Any<System.Text.Json.Nodes.JsonObject>());
    [Fact] void should_still_skip_a_protected_event_type_that_is_not_opted_in() => _batch.Events.Any(_ => _.EventType == "other-protected").ShouldBeFalse();
}
