// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Orleans.BroadcastChannel;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.given;

/// <summary>
/// A manager for target event store "Target" holding namespaces Default, Tenant1, Tenant2 and the malformed "raalabs,raalabs",
/// subscribed to event store "Source" whose existing namespaces are Default, Tenant1 and Tenant2.
/// </summary>
public class a_manager_over_several_namespaces : Specification
{
    protected const string SubscriptionName = "subscription";
    protected const string Malformed = "raalabs,raalabs";

    protected EventStoreSubscriptionsManager _manager;
    protected TestKitSilo _silo;
    protected IStorage _storage;
    protected readonly RecordingLogger _logger = new();
    protected readonly List<string> _requestedKeys = [];
    protected readonly Dictionary<string, IObserver> _observers = [];
    protected readonly List<string> _sourceNamespacesRequested = [];
    protected bool _observersAreSubscribed;
    protected readonly HashSet<string> _sourceHas = new(StringComparer.OrdinalIgnoreCase) { "Default", "Tenant1", "Tenant2" };
    protected readonly Dictionary<string, int> _unsubscribeFailures = [];
    protected readonly Dictionary<string, IEventStoreSubscriptionsManager> _otherManagers = [];
    protected readonly List<EventStoreName> _eventStores = ["Target", "Source", "Other"];
    protected Func<NamespaceAdded, Task> _onNamespaceAdded;
    internal CommittedSubscriptionEvents _history;
    protected readonly Dictionary<string, ObserverSubscription> _subscriptionOverrides = [];

    async Task Establish()
    {
        _silo = new TestKitSilo();
        _silo.AddService(Substitute.For<ILocalSiloDetails>());
        var subscriptionAdmission = Substitute.For<ISubscriptionAdmission>();
        subscriptionAdmission.Limit.Returns(2);
        _silo.AddService(subscriptionAdmission);
        _silo.AddService<Microsoft.Extensions.Logging.ILogger<EventStoreSubscriptionsManager>>(_logger);
        _storage = Substitute.For<IStorage>();
        _storage.GetEventStores().Returns(_ => Task.FromResult<IEnumerable<EventStoreName>>(_eventStores));
        _silo.AddObserverDefinitions(_storage);
        _history = _silo.AddCommittedSubscriptions(_storage, "Target");
        _silo.AddProbe<IEventStoreSubscriptionsManager>(identity =>
        {
            var key = identity.ToString();
            if (!_otherManagers.TryGetValue(key, out var manager))
            {
                manager = Substitute.For<IEventStoreSubscriptionsManager>();
                _otherManagers[key] = manager;
            }

            return manager;
        });

        var target = Substitute.For<INamespaces>();
        target.GetAll().Returns([EventStoreNamespaceName.Default, "Tenant1", "Tenant2", Malformed]);
        var source = Substitute.For<INamespaces>();
        source.GetCanonical(Arg.Any<EventStoreNamespaceName>()).Returns(call =>
        {
            var name = call.Arg<EventStoreNamespaceName>();
            _sourceNamespacesRequested.Add(name.Value);
            return Task.FromResult<EventStoreNamespaceName?>(_sourceHas.Contains(name.Value) ? name : null);
        });
        _silo.AddProbe<INamespaces>(identity => identity.ToString().Contains("Target") ? target : source);
        _silo.AddProbe<IObserver>(identity =>
        {
            var key = identity.ToString();
            _requestedKeys.Add(key);
            if (!_observers.TryGetValue(key, out var observer))
            {
                observer = Substitute.For<IObserver>();
                observer.IsSubscribed().Returns(_ => _observersAreSubscribed);
                observer.IsSubscriptionEstablished().Returns(true);
                observer.GetSubscription().Returns(_ => _subscriptionOverrides.GetValueOrDefault(key) ?? (_observersAreSubscribed
                    ? SubscriptionsManagerContext.LiveSubscription("Target", DefinitionFor().EventTypes.ToArray())
                    : ObserverSubscription.Unsubscribed));
                var observerKey = key;
                observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(_ =>
                {
                    if (_unsubscribeFailures.TryGetValue(observerKey, out var left) && left > 0)
                    {
                        _unsubscribeFailures[observerKey] = left - 1;
                        throw new InvalidOperationException("The unsubscribe failed.");
                    }

                    return true;
                });
                _observers[key] = observer;
            }

            return observer;
        });
        _manager = await _silo.CreateGrainAsync<EventStoreSubscriptionsManager>("Target");
        _history.Commit(DefinitionFor());
    }

    protected static string KeyFor(string @namespace, string subscription = SubscriptionName) => new ObserverKey($"{subscription}->Target", "Source", @namespace, EventSequenceId.Outbox).ToString();

    protected static EventStoreSubscriptionDefinition DefinitionFor() =>
        new(SubscriptionName, "Source", [new EventType("customer", 1)]);

    protected Task SeedPublishedRegistration() => _history.Store.Save(DefinitionFor());

    protected IEnumerable<string> RequestedKeys => _requestedKeys.Distinct();

    protected bool WasSubscribed(string @namespace) =>
        _observers.TryGetValue(KeyFor(@namespace), out var observer)
        && observer.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IObserver.Subscribe));

    protected async Task AttachNamespaceAdded()
    {
        var channel = Substitute.For<IBroadcastChannelSubscription>();
        channel.ChannelId.Returns(ChannelId.Create("namespaces", "Target"));
        channel.When(_ => _.Attach(Arg.Any<Func<NamespaceAdded, Task>>(), Arg.Any<Func<Exception, Task>>())).Do(call => _onNamespaceAdded = call.Arg<Func<NamespaceAdded, Task>>());
        await _manager.OnSubscribed(channel);
    }
}
