// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Contracts.Observation;
using Grpc.Core;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Services.Observation.for_Observers.when_waiting_for_completion;

public class and_the_wait_is_cancelled_while_reading_events : given.an_observer_with_filtered_event
{
    readonly CancellationTokenSource _cancellation = new();
    Exception _exception;

    void Establish()
    {
        SetFilters(new Concepts.Observation.ObserverFilters(["priority"]));

        // A cancelled cursor ends without an error and without the events it did not get to.
        _cursor.MoveNext().Returns(_ =>
        {
            _cancellation.Cancel();
            return false;
        });
    }

    void Destroy() => _cancellation.Dispose();

    async Task Because() => _exception = await Catch.Exception(() => _observers.WaitForCompletion(
        new WaitForObserverCompletionRequest
        {
            EventStore = "event-store",
            Namespace = "event-store-namespace",
            EventSequenceId = Concepts.EventSequences.EventSequenceId.Log,
            FirstEventSequenceNumber = 53UL,
            TailEventSequenceNumber = 53UL,
            EventTypeTails = [new AppendedEventTypeTail { EventType = new Contracts.Events.EventType { Id = "a-recorded", Generation = 1 }, SequenceNumber = 53UL }],
            TimeoutMilliseconds = 1_000
        },
        new CallContext(new CallOptions(cancellationToken: _cancellation.Token))));

    [Fact] void should_not_answer() => _exception.ShouldBeOfExactType<OperationCanceledException>();
}
