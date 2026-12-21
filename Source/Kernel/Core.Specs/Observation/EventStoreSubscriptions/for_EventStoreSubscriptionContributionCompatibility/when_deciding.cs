// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionContributionCompatibility;

public class when_deciding : Specification
{
    static readonly EventType _first = new("first", 1);
    static readonly EventType _second = new("second", 1);

    static EventStoreSubscriptionLifecycle.Live LiveWith(params EventType[] types) =>
        new(new EventStoreSubscriptionDefinition("subscription", "source", types), 1, [])
        {
            LegacyEventTypes = [],
            Contributions = new Dictionary<EventStoreSubscriptionContributor, IReadOnlyCollection<EventType>> { [new(null, "owner")] = types }
        };

    static EventStoreSubscriptionContributed Contribution(string owner = "owner", string source = "source", params EventType[] types) =>
        new(owner, null, source, types.Length == 0 ? [_second] : types);

    [Fact]
    void should_refuse_an_empty_set_because_it_would_read_everything()
    {
        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(new EventStoreSubscriptionLifecycle.NotLive([]), new("owner", null, "source", []));

        verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.NoEventTypes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void should_refuse_a_blank_owner(string owner)
    {
        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(new EventStoreSubscriptionLifecycle.NotLive([]), Contribution(owner));

        verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.InvalidOwner);
    }

    [Fact]
    void should_refuse_another_source_for_a_live_identifier()
    {
        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(LiveWith(_first), Contribution(source: "other"));

        verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.IdentifierInUse);
    }

    [Fact]
    void should_refuse_another_generation_delivery_as_constrained()
    {
        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(LiveWith(_first), Contribution() with { GenerationDelivery = EventGenerationDelivery.Pinned });

        verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.Constrained);
        verdict.Constraints.ShouldContainOnly(EventStoreSubscriptionConstraint.GenerationDelivery);
    }

    [Fact]
    void should_refuse_other_named_tags_as_constrained()
    {
        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(LiveWith(_first), Contribution() with { NamedTags = [new("audience", "internal")] });

        verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.Constrained);
        verdict.Constraints.ShouldContainOnly(EventStoreSubscriptionConstraint.NamedTags);
    }

    [Fact]
    void should_refuse_a_pin_at_another_generation()
    {
        var live = LiveWith(_first) with { Definition = new EventStoreSubscriptionDefinition("subscription", "source", [_first]) { GenerationDelivery = EventGenerationDelivery.Pinned } };

        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(
            live,
            Contribution(types: new EventType("first", 2)) with { GenerationDelivery = EventGenerationDelivery.Pinned });

        verdict.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.ConflictingPin);
    }

    [Fact]
    void should_only_touch_when_the_owner_already_contributed_the_same_set()
    {
        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(LiveWith(_first), Contribution(types: _first));

        verdict.Action.ShouldEqual(EventStoreSubscriptionContributionCompatibility.Decision.Covered);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_append_a_new_or_changed_contribution(bool alreadyLive)
    {
        EventStoreSubscriptionLifecycle lifecycle = alreadyLive ? LiveWith(_first) : new EventStoreSubscriptionLifecycle.NotLive([]);

        var verdict = EventStoreSubscriptionContributionCompatibility.Decide(lifecycle, Contribution(types: _second));

        verdict.Action.ShouldEqual(EventStoreSubscriptionContributionCompatibility.Decision.Append);
    }
}
