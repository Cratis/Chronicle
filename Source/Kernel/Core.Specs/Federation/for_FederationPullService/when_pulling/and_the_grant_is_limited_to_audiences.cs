// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation.for_FederationPullService.when_pulling;

public class and_the_grant_is_limited_to_audiences : given.a_pull_service
{
    FederatedEventBatch _batch;

    void Establish()
    {
        _grants.Add(GrantForCallerLimitedTo(["a"]));
        RegisterEventType("invited", EventTypeVisibility.Public);
        AppendAddressedTo("invited", 0, "a");
        AppendAddressedTo("invited", 1, "b");
        AppendAddressedTo("invited", 2, null);
        AppendAddressedTo("invited", 3, "a");
    }

    async Task Because() => _batch = await Pull();

    [Fact] void should_only_deliver_events_addressed_to_the_audience() => _batch.Events.Select(_ => _.SequenceNumber).ShouldContainOnly(0UL, 3UL);
    [Fact] void should_carry_the_named_tags_of_the_event() => _batch.Events.First().NamedTags!.Select(_ => (_.Name, _.Value)).ShouldContainOnly(("audience", "a"));
    [Fact] void should_advance_the_cursor_past_events_for_other_audiences() => _batch.NextSequenceNumber.ShouldEqual(4UL);
}
