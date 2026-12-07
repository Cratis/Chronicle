// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval.given;

/// <summary>
/// Sets up the sweep over a candidate whose durable subscription names clients on silos that the specs decide are connected.
/// </summary>
public abstract class a_candidate_with_a_record : an_unseen_observer_removal
{
    protected readonly Dictionary<ObserverId, ObserverDurableSubscription> _records = [];
    protected readonly IManagementGrain _management = Substitute.For<IManagementGrain>();
    protected readonly Dictionary<SiloAddress, Dictionary<string, bool>> _connected = [];
    protected bool _canBeRelied = true;
    protected bool _readFails;
    protected bool _lookupFails;

    protected override IDurableSubscriptionRecords? Records
    {
        get
        {
            var records = Substitute.For<IDurableSubscriptionRecords>();
            records.CanBeRelied.Returns(_canBeRelied);
            records.Get(Arg.Any<ObserverKey>()).Returns(Task.FromResult<ObserverDurableSubscription?>(null));
            records.GetAll(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceId>(), true).Returns(_ =>
                _readFails
                    ? Task.FromException<IReadOnlyDictionary<ObserverId, ObserverDurableSubscription>>(new InvalidOperationException("read"))
                    : Task.FromResult<IReadOnlyDictionary<ObserverId, ObserverDurableSubscription>>(new Dictionary<ObserverId, ObserverDurableSubscription>(_records)));
            records.GetAll(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceId>(), false).Returns(
                Task.FromResult<IReadOnlyDictionary<ObserverId, ObserverDurableSubscription>>(new Dictionary<ObserverId, ObserverDurableSubscription>()));
            return records;
        }
    }

    protected SiloAddress Silo(int port)
    {
        var silo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, port), 1);
        var clients = Substitute.For<IConnectedClients>();
        clients.IsConnected(Arg.Any<ConnectionId>()).Returns(call =>
            _connected[silo].TryGetValue(call.Arg<ConnectionId>().Value, out var connected) && connected);
        _connected[silo] = [];
        _grainFactory.GetGrain<IConnectedClients>(silo.ToParsableString(), Arg.Any<string>()).Returns(clients);
        _management.GetHosts(true).Returns(_ => _lookupFails
            ? Task.FromException<Dictionary<SiloAddress, SiloStatus>>(new InvalidOperationException("lookup"))
            : Task.FromResult(_connected.Keys.ToDictionary(address => address, _ => SiloStatus.Active)));
        _grainFactory.GetGrain<IManagementGrain>(0, Arg.Any<string>()).Returns(_management);
        return silo;
    }

    protected static ObserverDurableSubscriptionTarget Target(SiloAddress silo, string connection) => new(connection, silo.ToParsableString());

    protected static ObserverDurableSubscriptionStandby Standby(SiloAddress silo, string connection) => new(connection, silo.ToParsableString(), [], false, null, false, false);

    protected void Connect(SiloAddress silo, string connection) => _connected[silo][connection] = true;

    protected void Record(string observer, ObserverDurableSubscriptionTarget[] targets, ObserverDurableSubscriptionStandby[]? standbys = null, ObserverSubscriptionKind kind = ObserverSubscriptionKind.ClientReactor) =>
        _records[observer] = new ObserverDurableSubscription(kind, false, null, targets, standbys);

    protected IObserver GrainOf(string observer, string @namespace = First) =>
        _grains[new ObserverKey(observer, EventStore, @namespace, EventSequenceId.Log)];

    protected async Task<DateTimeOffset> LastSeen(string observer) =>
        (await _states[First].GetLastSeenAt([observer], _time.Now))[observer];
}
