// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_from_and_join_use_the_same_event_type_with_all_and_unmatched_join_fallback : Specification
{
    (int Subscriptions, long Count, bool HasKeyedFrom) _result;
    (int Subscriptions, long Count, bool HasKeyedFrom) _withoutFallback;

    async Task Because()
    {
        _result = await and_joining_with_every_event_mappings.ProjectJoin(false, fromAlsoJoins: true, subscribeToAllEvents: true, unmatchedJoinFallback: true);
        _withoutFallback = await and_joining_with_every_event_mappings.ProjectJoin(false, fromAlsoJoins: true, subscribeToAllEvents: true);
    }

    [Fact] void should_apply_the_every_mapper_once() => _result.Count.ShouldEqual(1);
    [Fact] void should_not_add_a_fallback_subscription_for_an_event_that_is_also_a_keyed_from() => _result.Subscriptions.ShouldEqual(_withoutFallback.Subscriptions);
}
