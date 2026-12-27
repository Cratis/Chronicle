// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.for_ImmediateProjection.when_getting_model_instance;

public class and_an_empty_batch_precedes_more_events : given.an_immediate_projection
{
    ProjectionResult _result;

    void Establish()
    {
        var eventType = new EventType("Changed", EventTypeGeneration.First);
        var batches = new Queue<AppendedEvent[]>(
        [
            [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(eventType, 1)],
            [],
            [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(eventType, 2)]
        ]);
        AppendedEvent[]? current = null;
        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(_ => batches.TryDequeue(out current));
        cursor.Current.Returns(_ => current ?? []);
        _eventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, eventSourceId: ReadModelKey, eventTypes: Arg.Any<IEnumerable<EventType>>())
            .Returns(cursor);
        _projection.GetEventTypes().Returns([eventType]);
        _projection.FoldForSingleReadModel(EventStoreNamespaceName.Default, Arg.Any<SingleReadModelProjectionState>(), Arg.Any<IEnumerable<AppendedEvent>>())
            .Returns(call => call.Arg<SingleReadModelProjectionState>());
    }

    async Task Because() => _result = await _grain.GetModelInstance();

    [Fact] void should_project_the_events_after_the_empty_batch() => _result.ProjectedEventsCount.ShouldEqual(2);
    [Fact] void should_report_the_last_handled_event() => _result.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)2);
}
