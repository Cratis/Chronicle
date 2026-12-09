// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Represents an implementation of <see cref="INamespaceRemover"/>.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for working with grains.</param>
/// <param name="storage">The <see cref="IStorage"/> for the event stores.</param>
/// <param name="reminderTable">The <see cref="IReminderTable"/> holding the persistent reminders of the observers.</param>
/// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
/// <param name="namespaceCasing">The namespace casing cache.</param>
/// <param name="grainDeactivation">The service for deactivating the namespace's grains across the cluster.</param>
public class NamespaceRemover(
    IGrainFactory grainFactory,
    IStorage storage,
    IReminderTable reminderTable,
    ILogger<NamespaceRemover> logger,
    INamespaceCasing namespaceCasing,
    INamespaceGrainDeactivation grainDeactivation) : INamespaceRemover
{
    const string ObserverGrainType = "observer";
    const int MaxRemovalAttempts = 5;
    static readonly TimeSpan _removalRetryDelay = TimeSpan.FromSeconds(1);

    /// <inheritdoc/>
    public async Task Remove(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        // Storage may match names to an existing database regardless of case, so a case variant of the default
        // namespace stands for it as well.
        if (string.Equals(@namespace.Value, EventStoreNamespaceName.Default.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw new NamespaceCannotBeRemoved(eventStore, @namespace);
        }

        logger.RemovingNamespace(eventStore, @namespace);
        var eventStoreStorage = storage.GetEventStore(eventStore);
        var namespaceStorage = eventStoreStorage.GetNamespace(@namespace);

        // A name with a comma can no longer be added, so once it stops being listed none of its grains can activate
        // again - not even to be removed. Its observers are therefore removed while it is still listed.
        var activatesOnlyWhileListed = NamespaceNameRules.ContainsComma(@namespace.Value);
        if (activatesOnlyWhileListed)
        {
            await RemoveObservers(eventStore, @namespace, eventStoreStorage, namespaceStorage);
        }

        // Any other namespace stops being listed first. The subscriptions between event stores re-subscribe the
        // forwarding observers of every listed namespace once a minute, which would otherwise subscribe an observer
        // again between it being unsubscribed and removed.
        var namespaces = grainFactory.GetGrain<INamespaces>(eventStore);
        await namespaces.Forget(@namespace);

        if (activatesOnlyWhileListed)
        {
            // An observer subscribed again before the namespace stopped being listed cannot activate to be removed
            // now. Its reminders would only wake it to fail, so they are removed from the reminder table directly.
            await RemoveRemindersOf(eventStore, @namespace);
        }
        else
        {
            await RemoveObservers(eventStore, @namespace, eventStoreStorage, namespaceStorage);
        }

        // Flush and release active grains while their data still exists, so deactivation cannot write into a dropped namespace.
        await grainDeactivation.DeactivateGrainsOf(eventStore, @namespace, waitUntilDeactivated: true);
        await eventStoreStorage.DropNamespace(@namespace);
        await eventStoreStorage.Namespaces.Delete(@namespace);

        // A subscription or append may have ensured the namespace again after the first Forget. Once its record
        // is deleted, clear that registration so a fresh grain can recreate it rather than trusting stale state.
        await namespaces.Forget(@namespace);
        namespaceCasing.Forget(eventStore, @namespace);

        // Grains activated by calls that raced removal may still hold released storage or stale state.
        // Deactivate them so the next call activates against fresh storage and can create the namespace again.
        await grainDeactivation.DeactivateGrainsOf(eventStore, @namespace, waitUntilDeactivated: false);

        logger.RemovedNamespace(eventStore, @namespace);
    }

    /// <summary>
    /// Try to parse the key of an observer grain.
    /// </summary>
    /// <param name="value">The key to parse.</param>
    /// <param name="key">The parsed <see cref="ObserverKey"/>.</param>
    /// <returns>True if the key was an observer key; otherwise false.</returns>
    internal static bool TryParseKey(string value, out ObserverKey key)
    {
        try
        {
            key = ObserverKey.Parse(value);
            return true;
        }
        catch (Exception)
        {
            key = ObserverKey.NotSet;
            return false;
        }
    }

    static async Task UnsubscribeAndRemove(IObserver observer)
    {
        for (var attempt = 1; ; attempt++)
        {
            await observer.Unsubscribe();
            try
            {
                await observer.Remove();
                return;
            }
            catch (ObserverRemovalNotAllowed) when (attempt < MaxRemovalAttempts)
            {
                // Subscribed again by a subscription that was already on its way; unsubscribe once more.
                await Task.Delay(_removalRetryDelay);
            }
        }
    }

    async Task RemoveObservers(EventStoreName eventStore, EventStoreNamespaceName @namespace, IEventStoreStorage eventStoreStorage, IEventStoreNamespaceStorage namespaceStorage)
    {
        // Every observer of the namespace is unsubscribed and removed. Removing an observer is what also removes its
        // reminders - left behind, they wake the observer at the next start and bring the namespace back.
        var definitions = (await eventStoreStorage.Observers.GetAll()).ToDictionary(_ => _.Identifier, _ => _.EventSequenceId);
        var fallbackSequences = (await namespaceStorage.GetEventSequences()).ToArray();
        foreach (var state in await namespaceStorage.Observers.GetAll())
        {
            if (definitions.TryGetValue(state.Identifier, out var sequence))
            {
                await UnsubscribeAndRemove(grainFactory.GetGrain<IObserver>(new ObserverKey(state.Identifier, eventStore, @namespace, sequence)));
                continue;
            }

            foreach (var eventSequenceId in fallbackSequences)
            {
                await RemoveObserverWithoutDefinition(new ObserverKey(state.Identifier, eventStore, @namespace, eventSequenceId));
            }
        }

        // Observers that never saved any state - the forwarding observers between event stores and the kernel's own
        // pattern observers - are not found above, but they hold reminders all the same. Find them by their reminders.
        foreach (var (observerKey, _) in await GetObserverReminders(eventStore, @namespace))
        {
            await UnsubscribeAndRemove(grainFactory.GetGrain<IObserver>(observerKey));
        }
    }

    async Task RemoveObserverWithoutDefinition(ObserverKey key)
    {
        try
        {
            await UnsubscribeAndRemove(grainFactory.GetGrain<IObserver>(key));
        }
        catch (ObserverKeyDoesNotMatchDefinition)
        {
            logger.SkippingMismatchingObserverAddress(key);
        }
    }

    async Task RemoveRemindersOf(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        foreach (var (_, reminder) in await GetObserverReminders(eventStore, @namespace))
        {
            await reminderTable.RemoveRow(reminder.GrainId, reminder.ReminderName, reminder.ETag ?? string.Empty);
        }
    }

    async Task<IEnumerable<(ObserverKey Key, ReminderEntry Reminder)>> GetObserverReminders(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        // The table is read in two ranges because the first does not include a reminder hashed to zero.
        var rows = (await reminderTable.ReadRows(0, uint.MaxValue)).Reminders
            .Concat((await reminderTable.ReadRows(uint.MaxValue, 0)).Reminders);

        var reminders = new List<(ObserverKey Key, ReminderEntry Reminder)>();
        var keys = new HashSet<ObserverKey>();
        foreach (var row in rows)
        {
            if (row.GrainId.Type.ToString() != ObserverGrainType) continue;
            if (!TryParseKey(row.GrainId.Key.ToString(), out var key)) continue;
            if (key.EventStore == eventStore && key.Namespace == @namespace && keys.Add(key)) reminders.Add((key, row));
        }

        return reminders;
    }
}
