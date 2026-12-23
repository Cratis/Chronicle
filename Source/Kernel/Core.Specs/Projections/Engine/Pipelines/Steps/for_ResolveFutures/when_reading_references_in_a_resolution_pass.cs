// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_reading_references_in_a_resolution_pass : given.a_resolve_futures_step_over_a_real_grain
{
    const int References = 100;
    const int Positions = 10;
    int _reads;
    AppendedEvent[] _events;

    void Establish()
    {
        _projection.GenerationDelivery.Returns(EventGenerationDelivery.Pinned);
        _events = Enumerable.Range(0, Positions).Select(i => FutureAt((ulong)i).Event).ToArray();
        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>()).Returns(call =>
        {
            _reads++;
            var start = call.ArgAt<EventSequenceNumber>(0);
            call.ArgAt<EventSequenceNumber>(1).ShouldEqual(start);
            var cursor = Substitute.For<IEventCursor>();
            cursor.Current.Returns([_events.Single(@event => @event.Context.SequenceNumber == start)]);
            cursor.MoveNext().Returns(true, false);
            return cursor;
        });
    }

    async Task Because()
    {
        var hydrator = new ProjectionFutureHydrator(_eventSequenceStorage);
        for (var index = 0; index < References; index++)
        {
            var future = FutureAt((ulong)(index % Positions)) with { IsReference = true };
            (await hydrator.Read(_projection, future))!.Context.SequenceNumber.ShouldEqual(future.Event.Context.SequenceNumber);
        }
    }

    [Fact] void should_read_each_position_once() => _reads.ShouldEqual(Positions);
}
