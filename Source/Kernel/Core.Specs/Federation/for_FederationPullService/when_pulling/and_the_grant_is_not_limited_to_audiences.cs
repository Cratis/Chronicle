// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation.for_FederationPullService.when_pulling;

public class and_the_grant_is_not_limited_to_audiences : given.a_pull_service
{
    FederatedEventBatch _batch;

    void Establish()
    {
        _grants.Add(GrantForCaller());
        RegisterEventType("invited", EventTypeVisibility.Public);
        AppendAddressedTo("invited", 0, "a");
        AppendAddressedTo("invited", 1, "b");
        AppendAddressedTo("invited", 2, null);
    }

    async Task Because() => _batch = await Pull();

    [Fact] void should_deliver_every_event_whatever_its_audience() => _batch.Events.Select(_ => _.SequenceNumber).ShouldContainOnly(0UL, 1UL, 2UL);
}
