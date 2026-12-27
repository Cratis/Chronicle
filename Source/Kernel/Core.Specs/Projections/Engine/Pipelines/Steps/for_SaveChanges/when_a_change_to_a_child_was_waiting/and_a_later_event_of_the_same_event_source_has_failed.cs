// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_a_change_to_a_child_was_waiting;

/// <summary>
/// The waiting change comes from the event source of the event that saves it. Only a retry of this event saves the change, so
/// the event source has to be retried from this event and not from the later one.
/// </summary>
public class and_a_later_event_of_the_same_event_source_has_failed : given.a_waiting_change_saved_on_its_own
{
    protected override Task<IEnumerable<FailedPartition>> SaveOfTheWaitingChange =>
        Task.FromResult<IEnumerable<FailedPartition>>([new(_context.Event.Context.EventSourceId, 5UL)]);

    void Establish()
    {
        _waitingEvent = _context.Event with { Context = _context.Event.Context with { SequenceNumber = 2UL } };
        _context = _context with { Event = _context.Event with { Context = _context.Event.Context with { SequenceNumber = 3UL } } };
    }

    Task Because() => SaveWaitingChange();

    [Fact] void should_keep_the_waiting_change() => _futures.DidNotReceiveWithAnyArgs().ResolveFuture(default!);
    [Fact] void should_retry_from_the_event() => _result.FailedPartitions.Min(failure => failure.EventSequenceNumber.Value).ShouldEqual(3UL);
}
