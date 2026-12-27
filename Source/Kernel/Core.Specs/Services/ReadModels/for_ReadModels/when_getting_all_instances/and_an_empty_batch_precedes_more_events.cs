// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_getting_all_instances;

public class and_an_empty_batch_precedes_more_events : given.a_projection_replay
{
    GetAllInstancesResponse _result;

    void Establish()
    {
        var batches = new Queue<AppendedEvent[]>(
        [
            [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(Mapped, 1)],
            [],
            [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(Mapped, 2)]
        ]);
        AppendedEvent[]? current = null;
        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(_ => batches.TryDequeue(out current));
        cursor.Current.Returns(_ => current ?? []);
        _eventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, eventSourceId: null, eventTypes: Arg.Any<IEnumerable<EventType>>())
            .Returns(cursor);
    }

    async Task Because() => _result = await _service.GetAllInstances(new()
    {
        EventStore = "test-store",
        Namespace = "test-namespace",
        ReadModelIdentifier = _readModelDefinition.Identifier,
        EventSequenceId = "event-log",
        EventCount = ulong.MaxValue
    });

    [Fact] void should_process_the_events_after_the_empty_batch() => _result.ProcessedEventsCount.ShouldEqual(2UL);
}
