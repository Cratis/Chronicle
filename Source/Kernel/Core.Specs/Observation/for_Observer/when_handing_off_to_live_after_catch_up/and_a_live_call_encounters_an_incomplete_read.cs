// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Metrics;
using Cratis.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_a_live_call_encounters_an_incomplete_read : given.an_observer_concluding_catch_up_behind_the_tail
{
    IReadOnlyList<AppendedEventsQueueObserverSubscription> _remainingSubscriptions;
    EventSequenceNumber _next;

    void Establish()
    {
        _log.AddRange([EventAt(11), EventAt(12)]);
        _read = (_, _) => Task.FromResult<IEventCursor>(new when_waking_from_dormancy.given.ListEventCursor([]));
    }

    async Task Because()
    {
        var grainFactory = Substitute.For<IGrainFactory>();
        var liveLaneObserver = Substitute.For<IObserver>();
        grainFactory.GetGrain<IObserver>(_observerKey).Returns(liveLaneObserver);
        liveLaneObserver.GetSubscription().Returns(_ => _observer.GetSubscription());
        liveLaneObserver.Handle(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>())
            .Returns(call => _observer.Handle(call.Arg<Key>(), call.Arg<IEnumerable<AppendedEvent>>()));

        var spilled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        liveLaneObserver.CatchUp().Returns(_ =>
        {
            spilled.SetResult();
            return Task.CompletedTask;
        });

        var taskFactory = Substitute.For<ITaskFactory>();
        taskFactory.Run(Arg.Any<Func<Task>>()).Returns(call => Task.Factory.StartNew(
            call.Arg<Func<Task>>(), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap());

        // Exercise dispatch from a lane that has already passed live-start verification.
        using var queue = new AppendedEventsQueue(
            taskFactory,
            grainFactory,
            Substitute.For<IMeter<AppendedEventsQueue>>(),
            Options.Create(new ChronicleOptions()),
            NullLogger<AppendedEventsQueue>.Instance);
        await queue.Subscribe(_observerKey, EventTypeSet.From([event_type]));
        await Conclude();
        await queue.Enqueue([_log[1]]);
        await spilled.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _remainingSubscriptions = await queue.GetSubscriptions();
        _next = (await _observer.GetState()).NextEventSequenceNumber;
    }

    [Fact] void should_spill_the_live_batch() => _remainingSubscriptions.ShouldBeEmpty();
    [Fact] void should_not_deliver_any_events() => _delivered.ShouldBeEmpty();
    [Fact] void should_not_advance_past_the_gap() => _next.Value.ShouldEqual(11UL);
}
