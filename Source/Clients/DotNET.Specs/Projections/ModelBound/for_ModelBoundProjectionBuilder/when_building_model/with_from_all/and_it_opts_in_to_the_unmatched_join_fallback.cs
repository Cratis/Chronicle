// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;

namespace Cratis.Chronicle.Projections.ModelBound.for_ModelBoundProjectionBuilder.when_building_model.with_from_all;

public class and_it_opts_in_to_the_unmatched_join_fallback : given.a_model_bound_projection_builder
{
    ProjectionDefinition _result;
    ProjectionDefinition _withoutOptIn;

    void Establish()
    {
        event_types = new EventTypesForSpecifications([typeof(Added)]);
        builder = new ModelBoundProjectionBuilder(naming_policy, event_types);
    }

    void Because()
    {
        _result = builder.Build(typeof(OptedIn));
        _withoutOptIn = builder.Build(typeof(NotOptedIn));
    }

    [Fact] void should_set_the_fallback() => _result.All.UnmatchedJoinFallback.ShouldBeTrue();
    [Fact] void should_leave_the_fallback_off_by_default() => _withoutOptIn.All.UnmatchedJoinFallback.ShouldBeFalse();

    [EventType]
    public record Added(string Value);

    public record OptedIn([Key] Guid Id, [property: FromAll(property: nameof(Added.Value), UnmatchedJoinFallback = true)] string LastValue);

    public record NotOptedIn([Key] Guid Id, [property: FromAll(property: nameof(Added.Value))] string LastValue);
}
