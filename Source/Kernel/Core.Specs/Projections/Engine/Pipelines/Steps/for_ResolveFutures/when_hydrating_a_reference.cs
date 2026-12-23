// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

[PerFactSpecificationLifecycle]
public class when_hydrating_a_reference : given.a_resolve_futures_step_over_a_real_grain
{
    [Fact]
    public async Task should_distinguish_a_missing_event_from_cancellation()
    {
        using var cancelled = new CancellationTokenSource();
        var future = ProjectionFutureReference.From(FutureAt(10), Concepts.EventSequences.EventSequenceId.Log);
        var cursor = Substitute.For<IEventCursor>();
        _eventSequenceStorage.GetRange(10, 10, cancellationToken: Arg.Any<CancellationToken>()).Returns(cursor);
        cursor.MoveNext().Returns(false);
        await Assert.ThrowsAsync<MissingEventForProjectionFuture>(() => new ProjectionFutureHydrator(_eventSequenceStorage).Read(_projection, future));

        cursor.MoveNext().Returns(_ =>
        {
            cancelled.Cancel();
            return false;
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ProjectionFutureHydrator(_eventSequenceStorage, cancelled.Token).Read(_projection, future));
    }

    [Fact]
    public async Task should_not_return_a_redacted_event_for_projection()
    {
        var future = ProjectionFutureReference.From(FutureAt(10), Concepts.EventSequences.EventSequenceId.Log);
        var redaction = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new EventType(GlobalEventTypes.Redaction, 1), 10);
        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(true, false);
        cursor.Current.Returns([redaction]);
        _eventSequenceStorage.GetRange(10, 10).Returns(cursor);
        (await new ProjectionFutureHydrator(_eventSequenceStorage).Read(_projection, future)).ShouldBeNull();
    }

    [Fact]
    public async Task should_surface_a_failed_release_and_retry_it_in_the_next_pass()
    {
        _projection.GenerationDelivery.Returns(EventGenerationDelivery.Pinned);
        var original = FutureAt(10);
        var future = ProjectionFutureReference.From(original, Concepts.EventSequences.EventSequenceId.Log);
        var read = 0;
        _eventSequenceStorage.GetRange(10, 10).Returns(_ =>
        {
            var cursor = Substitute.For<IEventCursor>();
            cursor.MoveNext().Returns(true, false);
            cursor.Current.Returns([original.Event]);
            return cursor;
        });
        _projection.ReleaseEvent(future.Event.Context.EventType, original.Event).Returns(_ =>
            ++read == 1 ? Task.FromException<AppendedEvent>(new InvalidOperationException()) : Task.FromResult(original.Event));

        await Assert.ThrowsAsync<InvalidOperationException>(() => new ProjectionFutureHydrator(_eventSequenceStorage).Read(_projection, future));
        (await new ProjectionFutureHydrator(_eventSequenceStorage).Read(_projection, future)).ShouldEqual(original.Event);
    }
}
