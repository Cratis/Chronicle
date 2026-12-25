// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Observation.for_ProductionEventsInRehearsals;

public class when_a_reactor_fails_reporting_the_only_event_it_was_sent : given.a_rehearsal_batch
{
    ReactorObserverSubscriber _reactor;
    ObserverSubscriberResult _result;

    void Establish()
    {
        _batch =
        [
            EventAt(9UL, BranchProvenance.ForWatermark(20UL, DateTimeOffset.UnixEpoch)),
            EventAt(10UL, BranchProvenance.ForMirror(21UL, DateTimeOffset.UnixEpoch))
        ];
        var mediator = Substitute.For<IReactorMediator>();
        mediator.When(_ => _.OnNext(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<TaskCompletionSource<ObserverSubscriberResult>>(), Arg.Any<TimeSpan?>(), Arg.Any<ObservationOrigin>()))
            .Do(call => call.Arg<TaskCompletionSource<ObserverSubscriberResult>>().SetResult(ObserverSubscriberResult.Failed(9UL, "Handler failed")));
        _reactor = new(mediator, NullLogger<ReactorObserverSubscriber>.Instance);
    }

    async Task Because() => _result = await _reactor.OnNextWithin(
        TimeSpan.Zero,
        "order-1",
        _batch,
        new ObserverSubscriberContext(new ConnectedClient { ConnectionId = "A" }),
        default,
        CancellationToken.None);

    [Fact] void should_keep_the_failure() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_report_the_failed_event_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
