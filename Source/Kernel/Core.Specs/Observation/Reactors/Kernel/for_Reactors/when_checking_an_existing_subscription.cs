// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Reactors.Kernel.for_Reactors;

public class when_checking_an_existing_subscription : given.registrations
{
    protected override Type ReactorType => typeof(ReactorWithTwoEvents);

    [Theory]
    [InlineData(null, 0)]
    [InlineData("not established", 1)]
    [InlineData("changed event types", 1)]
    [InlineData("different subscriber", 1)]
    [InlineData("dead owning silo", 1)]
    [InlineData("different owning silo", 1)]
    [InlineData("quarantined", 1)]
    [InlineData("retired", 1)]
    [InlineData("failed partition", 1)]
    [InlineData("replaying", 1)]
    [InlineData("dropped from the queue", 1)]
    [InlineData("dropped from the queue while routing", 1)]
    [InlineData("dropped from the queue while catching up", 0)]
    [InlineData("dropped from the queue while preparing catch-up", 0)]
    public async Task should_only_subscribe_if_the_established_subscription_is_not_reusable(string? reason, int subscriptions)
    {
        var key = new ObserverKey($"$system.{ReactorType.GetReactorId()}", _eventStore, EventStoreNamespaceName.Default, ReactorType.GetEventSequenceId());
        var eventTypes = ReactorType.GetEventTypes().Reverse().ToArray();
        var definition = new ObserverDefinition(key.ObserverId, eventTypes, key.EventSequenceId, ObserverType.Reactor, ObserverOwner.Kernel, false);
        var state = ObserverState.Empty with
        {
            RunningState = reason == "dropped from the queue while routing" ? ObserverRunningState.Unknown : ObserverRunningState.Active,
            AlertDisposition = reason == "retired" ? AlertDisposition.Retired : AlertDisposition.Active,
            IsReplaying = reason == "replaying",
            CatchingUpPartitions = reason == "dropped from the queue while catching up" ? new HashSet<Key> { "partition" } : new HashSet<Key>()
        };
        var owningSilo = reason == "different owning silo" ? SiloAddress.FromParsableString("127.0.0.2:11111@1") : _localSilo;
        var ownerStatus = reason == "dead owning silo" ? SiloStatus.Dead : SiloStatus.Active;
        _membership.CurrentSnapshot.Returns(new ClusterMembershipSnapshot(
            ImmutableDictionary<SiloAddress, ClusterMember>.Empty.Add(owningSilo, new(owningSilo, ownerStatus, "owner")),
            new MembershipVersion(1)));
        _observer.IsSubscriptionEstablished().Returns(reason != "not established");
        _observer.GetSubscription().Returns(new ObserverSubscription(
            key.ObserverId,
            key,
            reason == "changed event types" ? EventTypeSet.From(eventTypes.Take(1)) : EventTypeSet.From(eventTypes),
            reason == "different subscriber" ? typeof(IReactorObserverSubscriber<TenantReactor>) : typeof(IReactorObserverSubscriber<ReactorWithTwoEvents>),
            owningSilo,
            IsReplayable: false));
        _observer.GetInformation().Returns(new ObserverInformationSnapshot(definition, state, true, null));
        _observer.IsObserverQuarantined().Returns(reason == "quarantined");
        _observer.HasFailedPartitions().Returns(reason == "failed partition");
        _observer.IsPreparingCatchup().Returns(reason == "dropped from the queue while preparing catch-up");
        _queues.IsSubscribed(Arg.Any<ObserverKey>()).Returns(false);
        _queues.IsSubscribed(key).Returns(reason?.StartsWith("dropped from the queue") != true);

        var registrations = reason is null ? 3 : 1;
        for (var i = 0; i < registrations; i++)
        {
            await _reactors.DiscoverAndRegister(_eventStore, EventStoreNamespaceName.Default);
        }

        await _observer.Received(subscriptions).Subscribe<IReactorObserverSubscriber<ReactorWithTwoEvents>>(
            ObserverType.Reactor, Arg.Any<EventTypeSet>(), _localSilo, null, false);
    }

    [Reactor(systemEventStoreOnly: false)]
    public class ReactorWithTwoEvents : TenantReactor
    {
        public Task EventStoreAdded(EventStoreAdded @event, EventContext context) => Task.CompletedTask;
    }
}
