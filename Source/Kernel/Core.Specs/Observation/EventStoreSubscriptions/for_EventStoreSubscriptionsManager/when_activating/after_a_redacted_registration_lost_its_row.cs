// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Orleans.TestKit;
using Orleans.Timers;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_activating;

public class after_a_redacted_registration_lost_its_row : Specification
{
    const string Target = "Target";
    const string Source = "Source";
    const string Id = "outbox";
    const string SubscriptionReminder = "event-store-subscription-subscribe:" + Id;
    const string CleanupReminder = "event-store-subscription-cleanup:" + Id + "#" + Source;
    static readonly EventStoreSubscriptionDefinition _definition = new(Id, Source, [EventType.Unknown]);

    readonly INamespaces _namespaces = Substitute.For<INamespaces>().HasEveryNamespace();
    readonly IObserver _observer = Substitute.For<IObserver>();
    ObserverSubscription _installation = ObserverSubscription.Unsubscribed;
    EventStoreSubscriptionsManager _reactivated;
    bool _interruptCleanup;
    bool _wasPublishedAtRestart;
    bool _wasSubscribedAfterRestart;

    async Task Establish()
    {
        ConfigureObservers();
        var originalSilo = new TestKitSilo();
        var storage = originalSilo.AddEventStoreStorage();
        var history = originalSilo.AddCommittedSubscriptions(storage, Target);
        var registration = history.Commit(_definition);
        var original = await Activate(originalSilo);

        history.Redact(registration);
        _interruptCleanup = true;
        await TickRegisteredReminder(original, SubscriptionReminder);
        await originalSilo.DeactivateAsync(original);

        // Retain only the durable store, observer and reminders, not the manager's in-memory former sources.
        _interruptCleanup = false;
        var nextSilo = new TestKitSilo();
        nextSilo.AddService(storage);
        nextSilo.AddService(history.Serializer);
        nextSilo.AddService<IReminderRegistry>(originalSilo.ReminderRegistry);
        _reactivated = await Activate(nextSilo);
        _wasPublishedAtRestart = (await _reactivated.GetSubscriptionDefinitions()).Any();
        _wasSubscribedAfterRestart = _installation.IsSubscribed;
    }

    Task Because() => TickRegisteredReminder(_reactivated, CleanupReminder);

    [Fact] void should_have_no_registration_row_at_restart() => _wasPublishedAtRestart.ShouldBeFalse();
    [Fact] void should_still_have_an_installed_observer_before_cleanup() => _wasSubscribedAfterRestart.ShouldBeTrue();
    [Fact] void should_unsubscribe_the_observer_when_the_cleanup_reminder_fires() => _installation.IsSubscribed.ShouldBeFalse();

    static async Task TickRegisteredReminder(EventStoreSubscriptionsManager manager, string name)
    {
        var reminder = await manager.GetReminder(name) ?? throw new InvalidOperationException("The reminder was not scheduled.");
        await manager.ReceiveReminder(reminder.ReminderName, default);
    }

    void ConfigureObservers()
    {
        _namespaces.GetAll().Returns(_ => _interruptCleanup
            ? throw new InvalidOperationException("Cleanup was interrupted before reaching the observer.")
            : Task.FromResult<IEnumerable<EventStoreNamespaceName>>([EventStoreNamespaceName.Default]));
        _observer.GetSubscription().Returns(_ => _installation);
        _observer.IsSubscriptionEstablished().Returns(_ => _installation.IsSubscribed);
        _observer.Subscribe<IEventStoreSubscriptionObserverSubscriber>(ObserverType.External, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), Target, Arg.Any<bool>(), Arg.Any<ObserverFilters?>(), true, automatic: true)
            .Returns(_ =>
            {
                _installation = SubscriptionsManagerContext.LiveSubscription(Target, _definition.EventTypes.ToArray()) with { InstallationId = SubscriptionInstallationId.New() };
                return Task.CompletedTask;
            });
        _observer.UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>()).Returns(call =>
        {
            if (!_installation.IsSubscribed || _installation.InstallationId != call.Arg<SubscriptionInstallationId>())
            {
                return false;
            }

            _installation = ObserverSubscription.Unsubscribed;
            return true;
        });
    }

    Task<EventStoreSubscriptionsManager> Activate(TestKitSilo silo)
    {
        var key = new ObserverKey($"{Id}->{Target}", Source, EventStoreNamespaceName.Default, EventSequenceId.Outbox);
        silo.AddService(Substitute.For<ILocalSiloDetails>());
        silo.AddProbe(_ => _namespaces);
        silo.AddProbe<IObserver>(identity => identity.ToString() == key.ToString() ? _observer : throw new InvalidOperationException("Unexpected observer."));
        return silo.CreateGrainAsync<EventStoreSubscriptionsManager>(Target);
    }
}
