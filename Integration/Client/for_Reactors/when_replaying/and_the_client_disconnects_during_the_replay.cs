// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;
using context = Cratis.Chronicle.Integration.for_Reactors.when_replaying.and_the_client_disconnects_during_the_replay.context;

namespace Cratis.Chronicle.Integration.for_Reactors.when_replaying;

[Collection(ChronicleCollection.Name)]
public class and_the_client_disconnects_during_the_replay(context context) : Given<context>(context)
{
    public class context(ChronicleFixture chronicleFixture) : Specification<ChronicleFixture>(chronicleFixture)
    {
        // A replay hands a client at most 100 events per call by default, so the event after the first call is where
        // the replay can be interrupted with events behind it that are already acknowledged.
        public const int AcknowledgedEvents = 100;
        public const int OldEvents = AcknowledgedEvents + 1;
        public const int NewEvent = OldEvents + 1;

        public ReactorHeldDuringReplay Reactor;
        public (int Number, EventObservationState State)[] DeliveriesFromReplay;

        public override IEnumerable<Type> EventTypes => [typeof(SomeEvent)];

        protected override void ConfigureServices(IServiceCollection services)
        {
            Reactor = new(OldEvents);
            services.AddSingleton(Reactor);
        }

        async Task Because()
        {
            EventSourceId eventSourceId = "some source";
            var timeout = TimeSpanFactory.FromSeconds(30);
            var reactor = await EventStore.Reactors.Register<ReactorHeldDuringReplay>();
            await reactor.WaitTillActive(timeout);

            var appended = await EventStore.EventLog.AppendMany(
                eventSourceId,
                Enumerable.Range(1, OldEvents).Select(number => new SomeEvent(number)).ToArray<object>());
            await reactor.WaitTillReachesEventSequenceNumber(appended.SequenceNumbers.Last(), timeout);
            await Reactor.WaitTillDelivered(OldEvents, timeout);
            Reactor.Deliveries.Clear();

            var replayJobId = await EventStore.Reactors.Replay<ReactorHeldDuringReplay>();
            await Reactor.Held.WaitAsync(timeout);

            reactor.Disconnect();
            await reactor.WaitForState(ObserverRunningState.Disconnected, timeout);
            Reactor.Release();

            var appendedWhileAway = await EventStore.EventLog.Append(eventSourceId, new SomeEvent(NewEvent));

            reactor = await EventStore.Reactors.Register<ReactorHeldDuringReplay>();
            await Reactor.WaitTillDelivered(NewEvent, timeout);
            await EventStore.Jobs.WaitTillJobCompletesOrIsDeleted(replayJobId, timeout);
            await reactor.WaitTillReachesEventSequenceNumber(appendedWhileAway.SequenceNumber, timeout);
            await reactor.WaitTillActive(timeout);

            DeliveriesFromReplay = [.. Reactor.Deliveries];
        }
    }

    [Fact] void should_deliver_every_old_event() =>
        Context.DeliveriesFromReplay.Select(_ => _.Number).Where(_ => _ <= context.OldEvents).Distinct().Order()
            .ShouldEqual(Enumerable.Range(1, context.OldEvents));

    [Fact] void should_mark_every_old_event_as_replayed() =>
        Context.DeliveriesFromReplay.Where(_ => _.Number <= context.OldEvents)
            .All(_ => _.State.HasFlag(EventObservationState.Replay)).ShouldBeTrue();

    [Fact] void should_deliver_the_event_appended_while_away_once() =>
        Context.DeliveriesFromReplay.Count(_ => _.Number == context.NewEvent).ShouldEqual(1);

    [Fact] void should_not_replay_the_acknowledged_events_again() =>
        Context.DeliveriesFromReplay.Count(_ => _.Number <= context.AcknowledgedEvents).ShouldEqual(context.AcknowledgedEvents);
}
