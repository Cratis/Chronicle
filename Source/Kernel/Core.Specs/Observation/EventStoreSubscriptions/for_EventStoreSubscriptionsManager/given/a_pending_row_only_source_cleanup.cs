// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Orleans.TestKit;
using Orleans.Timers;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.given;

public class a_pending_row_only_source_cleanup : Specification
{
    const string Target = "Target";
    const string Source = "FormerSource";
    const string Subscription = "outbox";
    protected const string CleanupReminder = "event-store-subscription-cleanup:" + Subscription + "#" + Source;
    protected static readonly EventStoreSubscriptionDefinition _definition = new(Subscription, Source, [EventType.Unknown]);

    TestKitSilo _originalSilo;
    IStorage _storage;
    INamespaces _namespaces;
    bool _interruptCleanup;
    protected EventStoreSubscriptionsManager _manager;
    protected ObserverSubscription _installation;
    protected IObserver _observer;
    internal CommittedSubscriptionEvents _history;

    protected static async Task TickCleanup(EventStoreSubscriptionsManager manager)
    {
        var reminder = await manager.GetReminder(CleanupReminder) ?? throw new InvalidOperationException("The cleanup was not scheduled.");
        await manager.ReceiveReminder(reminder.ReminderName, default);
    }

    async Task Establish()
    {
        _originalSilo = new TestKitSilo();
        _storage = _originalSilo.AddEventStoreStorage();
        _history = _originalSilo.AddCommittedSubscriptions(_storage, Target);
        _namespaces = Substitute.For<INamespaces>().HasEveryNamespace();
        _namespaces.GetAll().Returns(_ => _interruptCleanup
            ? throw new InvalidOperationException("Cleanup was interrupted before reaching the observers.")
            : Task.FromResult<IEnumerable<EventStoreNamespaceName>>([EventStoreNamespaceName.Default]));
        _installation = SubscriptionsManagerContext.LiveSubscription(Target, [EventType.Unknown]) with { InstallationId = SubscriptionInstallationId.New() };
        _observer = Substitute.For<IObserver>();
        _observer.GetSubscription().Returns(_ => _installation);
        _observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(call =>
        {
            if (!_installation.IsSubscribed || _installation.InstallationId != call.Arg<SubscriptionInstallationId>())
            {
                return false;
            }

            _installation = ObserverSubscription.Unsubscribed;
            return true;
        });

        _manager = await Activate(_originalSilo);
        await _history.Store.Save(_definition);
        _history.Commit(_definition.Identifier, new EventStoreSubscriptionRemoved());
        _interruptCleanup = true;
        await _manager.Remove(_definition.Identifier);
        _interruptCleanup = false;
    }

    protected async Task<EventStoreSubscriptionsManager> Reactivate()
    {
        await _originalSilo.DeactivateAsync(_manager);
        var nextSilo = new TestKitSilo();

        // Carry only durable storage and reminders over to the new manager, not its grain state or pending sources.
        nextSilo.AddService<IReminderRegistry>(_originalSilo.ReminderRegistry);
        nextSilo.AddService(_storage);
        nextSilo.AddService(_history.Serializer);
        return await Activate(nextSilo);
    }

    Task<EventStoreSubscriptionsManager> Activate(TestKitSilo silo)
    {
        var key = new ObserverKey($"{Subscription}->{Target}", Source, EventStoreNamespaceName.Default, EventSequenceId.Outbox);
        silo.AddService(Substitute.For<ILocalSiloDetails>());
        silo.AddProbe(_ => _namespaces);
        silo.AddProbe<IObserver>(identity => identity.ToString() == key.ToString() ? _observer : throw new InvalidOperationException("Unexpected observer."));
        return silo.CreateGrainAsync<EventStoreSubscriptionsManager>(Target);
    }
}
