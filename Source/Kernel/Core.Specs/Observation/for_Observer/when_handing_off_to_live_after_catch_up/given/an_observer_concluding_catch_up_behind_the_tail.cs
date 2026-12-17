// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy.given;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage.EventSequences;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up.given;

public class an_observer_concluding_catch_up_behind_the_tail : when_going_dormant.given.a_subscribed_client_observer
{
    protected readonly JobId _job = JobId.New();
    protected readonly List<AppendedEvent> _log = [];
    protected readonly List<AppendedEvent> _delivered = [];
    protected readonly EventSequenceNumber _scannedByJob = 10UL;
    protected readonly ILiveDeliveryAdmission _admission = Substitute.For<ILiveDeliveryAdmission>();
    protected Func<EventSequenceNumber, EventSequenceNumber, Task<IEventCursor>> _read;

    protected static AppendedEvent EventAt(ulong sequence, string partition = "p", string tag = "matched")
    {
        var @event = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, sequence);
        return @event with { Context = @event.Context with { EventSourceId = partition, Tags = [tag] } };
    }

    protected static AppendedEvent RedactionAt(ulong sequence)
    {
        var original = EventAt(sequence);
        IDictionary<string, object?> content = new ExpandoObject();
        content[RedactionEventContent.OriginalEventTypeField] = event_type.Id.Value;
        return original with
        {
            Context = original.Context with { EventType = new(GlobalEventTypes.Redaction, EventTypeGeneration.First) },
            Content = (ExpandoObject)content
        };
    }

    protected override Observers CreateObserversConfig() => new()
    {
        WriteCoalescingInterval = 0,
        IdleDeactivationAfter = 0,
        DurableSubscriptions = Mode,
        DormantResumeMaxEvents = 4
    };

    protected Task Conclude() => _observer.CaughtUp(_job, _scannedByJob, _scannedByJob);

    protected Task<IEventCursor> ReadFromLog(EventSequenceNumber from, EventSequenceNumber through) =>
        Task.FromResult<IEventCursor>(new ListEventCursor(_log.Where(_ => _.Context.SequenceNumber >= from && _.Context.SequenceNumber <= through)));

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        _reactor ??= Substitute.For<IReactorObserverSubscriber>();
        silo.AddService(_admission);
        base.ConfigureProbes(silo);
    }

    async Task Establish()
    {
        _admission.TryEnter().Returns(true);
        _read = ReadFromLog;
        _eventSequence.GetTailSequenceNumber().Returns(_ => _log.Count == 0 ? _scannedByJob : _log[^1].Context.SequenceNumber);
        _eventSequenceStorage.GetTailSequenceNumber().Returns(_ => _log.Count == 0 ? _scannedByJob : _log[^1].Context.SequenceNumber);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(_ => Next(_.ArgAt<EventSequenceNumber>(0)));
        _eventSequenceStorage.GetNextSequenceNumberGreaterOrEqualThan(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), null)
            .Returns(_ => Next(_.ArgAt<EventSequenceNumber>(0)));
        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), null, Arg.Any<IEnumerable<EventType>>(), null, Arg.Any<CancellationToken>())
            .Returns(_ => _read(_.ArgAt<EventSequenceNumber>(0), _.ArgAt<EventSequenceNumber>(1)));
        _reactor.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(call =>
        {
            var events = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
            _delivered.AddRange(events);
            return ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber);
        });
        var subscription = await _observer.GetSubscription();
        _observer.SetSubscription(subscription with { Filters = new(["matched"]) });
        await _observer.RegisterCatchingUpPartitions(_job, null, []);
        _jobsManager.ClearReceivedCalls();
    }

    EventSequenceNumber Next(EventSequenceNumber from) =>
        _log.FirstOrDefault(_ => _.Context.SequenceNumber >= from)?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable;
}
