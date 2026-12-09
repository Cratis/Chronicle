// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_the_live_dispatch_backlog_fills : given.an_event_sequence
{
    readonly List<EventSequenceNumber> _stored = [];

    protected override TimeProvider EventTimeProvider { get; } = new given.TriggeredRepairDeadline();

    protected override void OnEventStored(AppendedEvent appendedEvent) => _stored.Add(appendedEvent.Context.SequenceNumber);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_recover_in_order_if_one_more_batch_overflows_the_backlog(bool overflow)
    {
        var live = new List<EventSequenceNumber>();
        var caughtUp = new List<EventSequenceNumber>();
        var releaseFirstHandover = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var spillStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSpill = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = TimeSpan.FromSeconds(5);
        _appendedEventsQueues.Enqueue(Arg.Any<IEnumerable<AppendedEvent>>()).Returns(call =>
        {
            live.AddRange(call.Arg<IEnumerable<AppendedEvent>>().Select(_ => _.Context.SequenceNumber));
            return releaseFirstHandover.Task;
        });
        _appendedEventsQueues.SpillToCatchup().Returns(_ =>
        {
            // Model a queue starting catch-up at the observer's cursor and reading the log as it stands now.
            var next = caughtUp.Count == 0 ? live[^1].Next() : caughtUp[^1].Next();
            caughtUp.AddRange(_stored.Where(number => number >= next));
            spillStarted.TrySetResult();
            return releaseSpill.Task;
        });

        try
        {
            // The first hand-over waits on the queue, then the following batches fill the backlog.
            for (var index = 0; index <= EventSequence.MaxPendingLiveDispatches; index++)
            {
                (await AppendAnEvent().WaitAsync(deadline, TimeProvider.System)).IsSuccess.ShouldBeTrue();
            }

            if (overflow)
            {
                (await AppendAnEvent().WaitAsync(deadline, TimeProvider.System)).IsSuccess.ShouldBeTrue();
            }

            releaseFirstHandover.SetResult();
            if (overflow)
            {
                await spillStarted.Task.WaitAsync(deadline, TimeProvider.System);
                (await AppendAnEvent().WaitAsync(deadline, TimeProvider.System)).IsSuccess.ShouldBeTrue();
            }
        }
        finally
        {
            releaseFirstHandover.TrySetResult();
            releaseSpill.TrySetResult();
        }

        await _eventSequence.LiveDispatchSettled.WaitAsync(deadline, TimeProvider.System);

        if (overflow)
        {
            live.ShouldContainOnly(_stored[0]);
            Assert.Equal(_stored.Skip(1), caughtUp);
        }
        else
        {
            Assert.Equal(_stored, live);
            caughtUp.ShouldBeEmpty();
        }
    }
}
