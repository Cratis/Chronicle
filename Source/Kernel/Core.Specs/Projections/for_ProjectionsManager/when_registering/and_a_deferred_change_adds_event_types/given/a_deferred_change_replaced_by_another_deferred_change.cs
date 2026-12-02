// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering.and_a_deferred_change_adds_event_types.given;

/// <summary>
/// A deferred change that is replaced by a later definition adding one more event type, which the specification
/// registers with <see cref="RegisterTheLatestDeferred"/> while the repair of the first is held at a point of its
/// choosing.
/// </summary>
public class a_deferred_change_replaced_by_another_deferred_change : a_change_adding_event_types_left_for_the_background_repair
{
    protected static readonly EventType[] _latestEventTypes = [.. _currentEventTypes, new("event-e", 1)];

    protected ProjectionDefinition _latest;

    void Establish()
    {
        _latest = _incoming with { Tags = ["latest"] };

        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(call => ReferenceEquals(call.ArgAt<ProjectionDefinition>(1), call.ArgAt<ProjectionDefinition>(2))
                ? ProjectionDefinitionCompareResult.Same
                : ProjectionDefinitionCompareResult.Different);

        var latestProjection = Substitute.For<Engine.IProjection>();
        latestProjection.EventTypes.Returns(_latestEventTypes);
        latestProjection.IsEventSourceKeyed.Returns(true);
        _projectionFactory
            .Create(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ReadModelDefinition>())
            .Returns(call => ReferenceEquals(call.ArgAt<ProjectionDefinition>(2), _latest)
                ? Task.FromResult(latestProjection)
                : BuildTheReplacedProjection());
    }

    /// <summary>
    /// Builds the projection of the definition that is replaced.
    /// </summary>
    /// <returns>The projection, when it is built.</returns>
    protected virtual Task<Engine.IProjection> BuildTheReplacedProjection() => Task.FromResult(_engineProjection);

    /// <summary>
    /// Registers the latest definition without subscribe budget, so its subscription is owed too.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task RegisterTheLatestDeferred()
    {
        SpendTheBudgetOfTheNextRegistration();
        await _grain.Register([_latest]);
    }
}
