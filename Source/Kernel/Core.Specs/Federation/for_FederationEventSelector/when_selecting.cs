// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation.for_FederationEventSelector;

public class when_selecting : Specification
{
    FederationEventSelector _selector;
    FederationEventSelector _tagFiltered;
    FederationEventSelector _none;

    void Establish()
    {
        _selector = new([new(["b", "a"], []), new(["c", "a"], [])]);
        _tagFiltered = new([new(["a"], [new NamedTag("region", "eu")])]);
        _none = new([]);
    }

    [Fact] void should_request_the_sorted_union_of_event_types() => string.Join(',', _selector.EventTypeIds).ShouldEqual("a,b,c");
    [Fact] void should_want_a_subscribed_type() => _selector.Wants("c").ShouldBeTrue();
    [Fact] void should_want_a_subscribed_type_with_generation() => _selector.Wants("c+2").ShouldBeTrue();
    [Fact] void should_not_want_another_type() => _selector.Wants("z").ShouldBeFalse();
    [Fact] void should_not_forward_when_a_named_tag_filter_is_not_satisfied_because_the_peer_sent_none() => _tagFiltered.Wants("a").ShouldBeFalse();
    [Fact] void should_not_forward_an_event_with_other_named_tags() => _tagFiltered.Wants("a", [new("region", "us")]).ShouldBeFalse();
    [Fact] void should_forward_an_event_whose_named_tags_match() => _tagFiltered.Wants("a", [new("region", "eu"), new("audience", "x")]).ShouldBeTrue();
    [Fact] void should_still_want_tagged_events_when_the_filter_is_empty() => _selector.Wants("a", [new("region", "eu")]).ShouldBeTrue();
    [Fact] void should_request_nothing_without_subscriptions() => _none.EventTypeIds.ShouldBeEmpty();
}
