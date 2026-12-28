// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Chronicle.Testing.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Testing.Reactors.for_ReactorScenario.when_redelivering_a_guarded_effect_after_a_lost_reply.given;

public class a_committed_effect_whose_reply_was_lost : Specification
{
    protected EventStoreForTesting _eventStore;
    protected ReactorScenario<GuardedReservationReactor> _scenario;
    protected RecordedOccurrence _occurrence;
    protected Exception? _firstError;
    protected int _afterFirstDelivery;

    async Task Establish()
    {
        _eventStore = new EventStoreForTesting();
        _eventStore.Capabilities.Current();
        var sideEffectHandlers = new ReactorSideEffectHandlers(new KnownInstancesOf<IReactorSideEffectHandler>(
        [
            new EventsWithConcurrencyScopesResultHandler()
        ]));
        _scenario = new ReactorScenario<GuardedReservationReactor>(sideEffectHandlers: sideEffectHandlers, eventStore: _eventStore);
        var dependency = EventSourceId.New();
        var seed = await _eventStore.EventLog.Append(dependency, new ReservationMade(dependency.Value));
        seed.IsSuccess.ShouldBeTrue();
        _scenario.Services.AddSingleton(new ConcurrencyScope(seed.SequenceNumber, dependency));
        _occurrence = await _scenario.Given.ForEventSource(EventSourceId.New()).History(new ReservationMade(dependency.Value));
        _eventStore.Replies.DropNext(DroppedReply.Append);
        _firstError = await Catch.Exception(() => _scenario.Redeliver(_occurrence));
        _afterFirstDelivery = await CountReturnedEvents();
    }

    void Destroy()
    {
        _scenario.Dispose();
        _eventStore.Dispose();
    }

    protected async Task<int> CountReturnedEvents()
    {
        var returned = typeof(MemberActivityRecorded).GetEventType();
        var events = await _eventStore.EventLog.GetFromSequenceNumber(EventSequenceNumber.First);
        return events.Count(_ => _.Context.EventType.Id == returned.Id);
    }
}
