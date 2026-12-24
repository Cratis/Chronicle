// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Sinks;
using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_a_definition_refresh_replaced_the_pipeline : given.a_run_failing_at_its_third_event
{
    void Establish()
    {
        _thirdEvent = _thirdEvent with { Context = _thirdEvent.Context with { EventType = new("new-event", 1) } };
        var updated = _definition with { IsRewindable = false };
        _storage.GetEventStore(_key.EventStore).Projections.Get(_key.ObserverId).Returns(updated);
        _factory.Create(_key.EventStore, _key.Namespace, updated, Arg.Any<Concepts.ReadModels.ReadModelDefinition>())
            .Returns(Task.FromException<Engine.IProjection>(new MissingKeyResolverForEventType(_thirdEvent.Context.EventType)));
        _cachedPipeline.FlushBulk().Returns(new BulkFlushResult(null, [new FailedPartition(_partition, 2UL)]));
    }

    Task Because() => Deliver();

    [Fact] void should_fail() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_flush_the_pipeline_that_made_the_writes() => _result.FailedAt.ShouldEqual((EventSequenceNumber)2UL);
}
