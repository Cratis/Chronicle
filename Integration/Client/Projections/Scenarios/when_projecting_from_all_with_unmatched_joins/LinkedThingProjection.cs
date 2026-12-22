// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.Projections.Scenarios.when_projecting_from_all_with_unmatched_joins;

public class LinkedThingProjection : IProjectionFor<LinkedThing>
{
    /// <inheritdoc/>
    public void Define(IProjectionBuilderFor<LinkedThing> builder) => builder
        .From<ThingStarted>(_ => _.Set(model => model.LinkId).To(@event => @event.LinkId))
        .Join<ThingLinked>(_ => _.On(model => model.LinkId).UsingKey(@event => @event.LinkId))
        .FromAll(_ => _.Count(model => model.EventCount).WithUnmatchedJoinFallback());
}
