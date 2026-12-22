// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;

/// <summary>
/// A performing job step that delivers one partition to a connected client reactor, recording every call it receives.
/// Every empty event counts as two bytes (<c lang="json">{}</c>) against a byte bound.
/// </summary>
public class a_client_without_page_delivery : a_performing_job_step
{
    protected readonly List<ulong[]> _calls = [];
    protected IReactorObserverSubscriber _client;
    protected Func<ulong[], int, ObserverSubscriberResult> _answer = (events, _) => ObserverSubscriberResult.Ok(events[^1]);

    protected static AppendedEvent EventOfSize(ulong sequenceNumber, int padding = 0)
    {
        var content = new ExpandoObject();
        if (padding > 0)
        {
            ((IDictionary<string, object?>)content)["data"] = new string('x', padding);
        }

        return CreateEvent(sequenceNumber, "module") with { Content = content };
    }

    protected string CallsAsText() => string.Join('|', _calls.Select(_ => string.Join(',', _)));

    protected void Deliver(Type subscriberType, params AppendedEvent[] events)
    {
        var silo = SiloAddress.FromParsableString("127.0.0.1:11111@1");
        var target = new ObserverSubscriberTarget(silo, new ConnectedClient { ConnectionId = "A" });
        var subscription = new ObserverSubscription(_performState.ObserverKey.ObserverId, _performState.ObserverKey, [], subscriberType, silo) { Targets = [target] };
        _observer.GetSubscription().Returns(subscription);
        _client = Substitute.For<IReactorObserverSubscriber>();
        _client.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var sequenceNumbers = call.Arg<IEnumerable<AppendedEvent>>().Select(_ => _.Context.SequenceNumber.Value).ToArray();
                _calls.Add(sequenceNumbers);
                return Task.FromResult(_answer(sequenceNumbers, _calls.Count));
            });
        _client.Drain().Returns(Task.CompletedTask);
        _silo.AddProbe(_ => _client);
        _jobStep.SetupForTesting(_observer, subscription);
        _performState.EventObservationState = EventObservationState.None;
        _eventCursor.Current.Returns(events);
    }
}
