// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.given;

/// <summary>
/// A manager for target event store "Target" with namespaces Default, Tenant1 and Tenant2, subscribed to event store "Source",
/// that reads the durable subscription records of its observers. Every observer counts the calls it receives.
/// </summary>
public class a_manager_reading_durable_records : Specification
{
    protected const string SubscriptionName = "subscription";
    protected const string ReminderName = $"event-store-subscription-subscribe:{SubscriptionName}";
    protected static readonly string[] Namespaces = ["Default", "Tenant1", "Tenant2"];
    protected static readonly EventType EventType = new("5db7cfa2-0fcb-4791-b174-83ff2806d654", EventTypeGeneration.First);
    protected static readonly EventType SecondEventType = new("second", EventTypeGeneration.First);
    protected static readonly ClusterReleaseSummary MixedReleases = new([(new(19, 262, 0), 1), (new(19, 264, 0), 1)], 0, 0);
    protected static readonly ClusterReleaseSummary AtFloor = new([(new(19, 263, 0), 2)], 0, 0);

    protected EventStoreSubscriptionsManager _manager;
    protected TestKitSilo _silo;
    protected readonly RecordingLogger _logger = new();
    protected IObserverDefinitionsStorage _definitions;
    protected IDurableSubscriptionRecords _records;
    protected readonly Dictionary<string, IObserver> _observers = [];
    protected readonly HashSet<string> _recorded = [];
    protected bool _recordsCanBeRelied = true;
    protected bool _observersAreSubscribed;
    protected IClusterReleases? _releases;
    internal CommittedSubscriptionEvents _history;

    protected int ObserverCalls => _observers.Values.Sum(observer => observer.ReceivedCalls().Count());

    protected static EventStoreSubscriptionDefinition Definition(params EventType[] eventTypes) =>
        new(SubscriptionName, "Source", eventTypes.Length == 0 ? [EventType] : eventTypes);

    protected static ObserverKey KeyFor(string @namespace) => new($"{SubscriptionName}->Target", "Source", @namespace, EventSequenceId.Outbox);

    protected async Task CreateManager(Func<Task>? beforeActivation = null)
    {
        SetUpSilo();
        if (beforeActivation is not null)
        {
            await beforeActivation();
        }

        _manager = await _silo.CreateGrainAsync<EventStoreSubscriptionsManager>("Target");
    }

    void SetUpSilo()
    {
        _silo = new TestKitSilo();
        var storage = Substitute.For<IStorage>();
        storage.GetEventStores().Returns(["Target", "Source", "FormerSource", "Other"]);
        _definitions = _silo.AddObserverDefinitions(storage);
        _history = new CommittedSubscriptionEvents(storage.GetEventStore("Target"), "Target");
        _silo.AddService(_history.Serializer);
        _silo.AddService<Microsoft.Extensions.Logging.ILogger<EventStoreSubscriptionsManager>>(_logger);
        _definitions.Get(Arg.Any<ObserverId>()).Returns(ObserverDefinition.Empty with { EventTypes = [EventType] });
        _silo.AddService(Substitute.For<ILocalSiloDetails>());
        if (_releases is not null)
        {
            _silo.AddService(_releases);
        }

        _records = Substitute.For<IDurableSubscriptionRecords>();
        _records.CanBeRelied.Returns(_ => _recordsCanBeRelied);
        _records.Get(Arg.Any<ObserverKey>()).Returns(call =>
            Task.FromResult<ObserverDurableSubscription?>(_recorded.Contains(call.Arg<ObserverKey>().Namespace.Value)
                ? new ObserverDurableSubscription(ObserverSubscriptionKind.EventStoreSubscription, false, null, [])
                : null));
        _silo.AddService(_records);

        var target = Substitute.For<INamespaces>();
        target.GetAll().Returns(Namespaces.Select(name => new EventStoreNamespaceName(name)).ToArray());
        target.HasEveryNamespace();
        _silo.AddProbe<INamespaces>(_ => target);
        _silo.AddProbe<IObserver>(identity =>
        {
            var key = identity.ToString();
            if (!_observers.TryGetValue(key, out var observer))
            {
                observer = Substitute.For<IObserver>();
                var installation = SubscriptionsManagerContext.LiveSubscription("Target", [EventType]) with { InstallationId = SubscriptionInstallationId.New() };
                var unsubscribed = false;
                bool IsSubscribed() => _observersAreSubscribed && !unsubscribed;

                observer.IsSubscribed().Returns(_ => IsSubscribed());
                observer.GetSubscription().Returns(_ => IsSubscribed() ? installation : ObserverSubscription.Unsubscribed);
                observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(call =>
                {
                    if (!IsSubscribed() || installation.InstallationId != call.Arg<SubscriptionInstallationId>())
                    {
                        return false;
                    }

                    unsubscribed = true;
                    return true;
                });
                observer.IsSubscriptionEstablished().Returns(true);
                _observers[key] = observer;
            }

            return observer;
        });
    }

    protected async Task SeedPublishedRegistration(EventStoreSubscriptionDefinition definition)
    {
        _history.Commit(definition);
        await _history.Store.Save(definition);
    }

    protected IObserver ObserverOf(string @namespace) => _observers[KeyFor(@namespace).ToString()];

    protected bool WasSubscribed(string @namespace) =>
        ObserverOf(@namespace).ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IObserver.Subscribe));

    protected Task Tick() => _manager.ReceiveReminder(ReminderName, default);
}
