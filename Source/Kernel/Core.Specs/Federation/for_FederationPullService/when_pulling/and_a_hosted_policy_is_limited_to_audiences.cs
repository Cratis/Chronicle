// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation.for_FederationPullService.when_pulling;

public class and_a_hosted_policy_is_limited_to_audiences : given.a_pull_service
{
    FederatedEventBatch _batch;

    void Establish()
    {
        AdmitHostedPeer(audiences: ["a", "c"]);
        RegisterEventType("invited", EventTypeVisibility.Public);
        AppendAddressedTo("invited", 0, "a");
        AppendAddressedTo("invited", 1, "b");
        AppendAddressedTo("invited", 2, "c");
    }

    async Task Because() => _batch = await Pull();

    [Fact] void should_only_deliver_events_addressed_to_one_of_the_audiences() => _batch.Events.Select(_ => _.SequenceNumber).ShouldContainOnly(0UL, 2UL);
}
