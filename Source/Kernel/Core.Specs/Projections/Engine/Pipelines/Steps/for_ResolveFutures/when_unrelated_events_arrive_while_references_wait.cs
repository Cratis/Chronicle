// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_unrelated_events_arrive_while_references_wait : given.a_resolve_futures_step_over_a_real_grain
{
    const int Waiting = 20;
    const int UnrelatedEvents = 3;
    int _eventReads;

    async Task Establish()
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        (_grain, _) = await a_persisted_futures_store.CreateStore(_telemetry, FuturesTelemetry.Key, releases: releases);
        for (ulong sequence = 1; sequence <= Waiting; sequence++)
        {
            await _grain.AddPinnedFuture(ProjectionFutureReference.From(FutureAt(sequence), Concepts.EventSequences.EventSequenceId.Log));
        }

        _projection.GenerationDelivery.Returns(EventGenerationDelivery.Pinned);
        _projection.OwnEventTypes.Returns([]);
        _projection.ReleaseEvent(Arg.Any<EventType>(), Arg.Any<AppendedEvent>()).Returns(call => call.Arg<AppendedEvent>());
        _child.HasParent.Returns(true);
        _child.ChildProjections.Returns([]);
        _child.EventTypes.Returns([_event.Context.EventType]);
        var resolver = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        _child.GetKeyResolverFor(_event.Context.EventType).Returns(resolver.FromParentHierarchy(
            _child,
            resolver.FromEventValueProvider(EventValueProviders.EventContent("childId")),
            resolver.FromEventValueProvider(EventValueProviders.EventContent("parentId")),
            "id"));
        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>()).Returns(call =>
        {
            _eventReads++;
            var stored = FutureAt(call.ArgAt<EventSequenceNumber>(0)).Event with { Content = new { parentId = "another-parent", childId = "child" }.AsExpandoObject() };
            var cursor = Substitute.For<IEventCursor>();
            cursor.Current.Returns([stored]);
            cursor.MoveNext().Returns(true, false);
            return cursor;
        });
        _step = new ResolveFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _typeFormats, _objectComparer, _futureProtection, _logger, _eventSequenceStorage, _sink, _telemetry.Metrics, FuturesTelemetry.Key)
        {
            ClusterReleases = releases
        };
    }

    async Task Because()
    {
        for (var index = 0; index < UnrelatedEvents; index++)
        {
            await _step.Perform(_projection, _context);
        }
    }

    [Fact] void should_read_each_waiting_event_only_in_the_first_pass() => _eventReads.ShouldEqual(Waiting);
    [Fact] void should_transfer_the_list_only_once() => EntriesReturned.Sum().ShouldEqual(Waiting);
    [Fact] void should_keep_the_futures_pending() => _tracker.Futures.Count.ShouldEqual(Waiting);
}
