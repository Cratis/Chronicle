// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Records and withdraws owner contributions to event store subscriptions.
/// </summary>
/// <remarks>
/// Every change is decided against the committed history and appended in one atomic append under the concurrency scope of that
/// history's tail, so two owners changing the same subscription at once cannot overwrite each other: the loser re-reads and decides again.
/// </remarks>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for the system event sequence and the subscriptions manager.</param>
/// <param name="storage">The <see cref="IStorage"/> the committed history is read from.</param>
/// <param name="serializer">The <see cref="IEventSerializer"/> that reads and writes the events.</param>
/// <param name="options">The <see cref="IOptions{ChronicleOptions}"/> configuration.</param>
/// <param name="releases">The <see cref="IClusterReleases"/> that tells whether every silo folds contributions.</param>
/// <param name="proof">The <see cref="IKernelEventProof"/> the history verifies registrations with, if any.</param>
/// <param name="logger">The logger.</param>
internal sealed class EventStoreSubscriptionContributionService(
    IGrainFactory grainFactory,
    IStorage storage,
    IEventSerializer serializer,
    IOptions<ChronicleOptions> options,
    IClusterReleases releases,
    IKernelEventProof? proof,
    ILogger<EventStoreSubscriptionContributionService> logger)
{
    const int Attempts = 8;

    /// <summary>
    /// Checks whether a store name is reserved and cannot participate in a subscription.
    /// </summary>
    /// <param name="eventStore">The event store name.</param>
    /// <returns>Whether the store is reserved.</returns>
    internal static bool IsReserved(EventStoreName eventStore) =>
        SystemStoreAccess.IsSystem(eventStore.Value) || SystemStoreAccess.HasKeySeparator(eventStore.Value);

    /// <summary>
    /// Records a contribution.
    /// </summary>
    /// <param name="target">The target event store.</param>
    /// <param name="id">The subscription identifier.</param>
    /// <param name="contribution">The contribution.</param>
    /// <returns>The <see cref="EventStoreSubscriptionContributionOutcome"/>.</returns>
    internal async Task<EventStoreSubscriptionContributionOutcome> Contribute(EventStoreName target, EventStoreSubscriptionId id, EventStoreSubscriptionContributed contribution)
    {
        if (!SubscriptionContributionsFloor.IsReached(releases)) return EventStoreSubscriptionContributionOutcome.Refused(EventStoreSubscriptionContributionRefusal.NotYetAvailable);

        var history = HistoryFor(target);
        var manager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(target.Value);
        var sequence = grainFactory.GetSystemEventSequence(target.Value);
        var position = EventSequenceNumber.Unavailable;
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var committed = await history.Read(id);
            var verdict = EventStoreSubscriptionContributionCompatibility.Decide(committed.Lifecycle, contribution);
            if (verdict.Action == EventStoreSubscriptionContributionCompatibility.Decision.Refuse)
            {
                return EventStoreSubscriptionContributionOutcome.Refused(verdict.Refusal, [.. verdict.Constraints]);
            }

            if (verdict.Action == EventStoreSubscriptionContributionCompatibility.Decision.Covered)
            {
                if (!await manager.TryTouch(id, committed.Tail)) continue;
                position = committed.Tail;
                break;
            }

            var result = await Append(sequence, id, committed.Tail, [contribution]);
            if (result.HasConcurrencyViolations) continue;
            position = result.SequenceNumbers.Last();
            break;
        }

        if (!position.IsActualValue) return EventStoreSubscriptionContributionOutcome.Refused(EventStoreSubscriptionContributionRefusal.Contended);

        var effective = (await history.Read(id)).Definition;
        await Reconcile(target, id, manager, effective);
        var ready = effective is not null && await WaitUntilReady(target, history, position, contribution, effective);
        return EventStoreSubscriptionContributionOutcome.Succeeded(ready);
    }

    /// <summary>
    /// Withdraws a contribution.
    /// </summary>
    /// <param name="authorizedSource">The source event store the caller was authorized to read.</param>
    /// <param name="target">The target event store.</param>
    /// <param name="id">The subscription identifier.</param>
    /// <param name="contributor">The contributor that withdraws.</param>
    /// <returns>The <see cref="EventStoreSubscriptionContributionOutcome"/>.</returns>
    internal async Task<EventStoreSubscriptionContributionOutcome> Withdraw(EventStoreName authorizedSource, EventStoreName target, EventStoreSubscriptionId id, EventStoreSubscriptionContributor contributor)
    {
        if (!SubscriptionContributionsFloor.IsReached(releases)) return EventStoreSubscriptionContributionOutcome.Refused(EventStoreSubscriptionContributionRefusal.NotYetAvailable);

        var history = HistoryFor(target);
        var manager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(target.Value);
        var sequence = grainFactory.GetSystemEventSequence(target.Value);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var committed = await history.Read(id);
            if (committed.Definition is { } definition && definition.SourceEventStore != authorizedSource)
            {
                return EventStoreSubscriptionContributionOutcome.Refused(EventStoreSubscriptionContributionRefusal.IdentifierInUse);
            }

            var events = EventStoreSubscriptionContributionWithdrawal.EventsFor(committed.Lifecycle, contributor);
            if (events.Count == 0) return EventStoreSubscriptionContributionOutcome.Succeeded(true);

            var result = await Append(sequence, id, committed.Tail, events);
            if (result.HasConcurrencyViolations) continue;
            await Reconcile(target, id, manager, (await history.Read(id)).Definition);
            return EventStoreSubscriptionContributionOutcome.Succeeded(true);
        }

        return EventStoreSubscriptionContributionOutcome.Refused(EventStoreSubscriptionContributionRefusal.Contended);
    }

    static Identity CausedBy()
    {
        if (RequestContext.Get(WellKnownKeys.UserIdentity) is string subject && !string.IsNullOrWhiteSpace(subject))
        {
            var name = RequestContext.Get(WellKnownKeys.UserName) as string;
            var userName = RequestContext.Get(WellKnownKeys.UserPreferredUserName) as string;
            return new Identity(subject, string.IsNullOrWhiteSpace(name) ? subject : name, string.IsNullOrWhiteSpace(userName) ? subject : userName);
        }

        return Identity.System;
    }

    static async Task<bool> ConfirmWildcard(EventStoreSubscriptionHistory history, EventSequenceNumber position, EventStoreSubscriptionDefinition requested, EventStoreSubscriptionDefinition? published)
    {
        // The shared readiness check treats an empty policy as having no required types. Verify that
        // the submitted types stayed covered and that the legacy wildcard itself was published.
        if (published?.EventTypes.Any() != false) return false;

        var displaced = false;
        var committed = await history.Read(requested.Identifier, (sequence, lifecycle) =>
        {
            if (sequence >= position && !CoversContribution(lifecycle, requested)) displaced = true;
        });
        return !displaced && EventStoreSubscriptionCoverage.Matches(committed.Definition, published);
    }

    static bool CoversContribution(EventStoreSubscriptionLifecycle lifecycle, EventStoreSubscriptionDefinition requested) =>
        lifecycle is EventStoreSubscriptionLifecycle.Live live && EventStoreSubscriptionCoverage.Covers(
            live.Definition,
            live.LegacyEventTypes is { Count: 0 } ? requested with { EventTypes = [] } : requested);

    EventStoreSubscriptionHistory HistoryFor(EventStoreName target) =>
        new(storage.GetEventStore(target), serializer, options.Value.Authentication.EnforceStoreEntitlements ? proof : null);

    async Task<AppendManyResult> Append(IEventSequence sequence, EventStoreSubscriptionId id, EventSequenceNumber tail, IEnumerable<object> events)
    {
        var toAppend = events.Select(@event => new EventToAppend(
            EventSourceType.Default,
            id.Value,
            EventStreamType.All,
            EventStreamId.Default,
            @event.GetType().GetEventType(),
            [],
            serializer.Serialize(@event))).ToArray();

        // Every event of one change is appended together, under the scope of the tail the change was decided against.
        var result = await sequence.AppendMany(toAppend, CorrelationId.New(), [], CausedBy(), EventStoreSubscriptionWithdrawal.ScopeFor(id.Value, tail));
        if (!result.HasConcurrencyViolations && (!result.IsSuccess || !result.ConcurrencyCheckPerformed))
        {
            throw new InvalidOperationException("The event store subscription contribution could not be appended.");
        }

        return result;
    }

    async Task Reconcile(EventStoreName target, EventStoreSubscriptionId id, IEventStoreSubscriptionsManager manager, EventStoreSubscriptionDefinition? definition)
    {
        try
        {
            if (definition is null)
            {
                await manager.Remove(id);
                return;
            }

            await manager.Add(definition);
            await manager.SourceEventStoreAdded(definition.SourceEventStore);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The committed log is the acknowledgement. Reconciliation can catch up separately.
            logger.ReconcileFailed(ex, target.Value, id.Value);
        }
    }

    async Task<bool> WaitUntilReady(EventStoreName target, EventStoreSubscriptionHistory history, EventSequenceNumber position, EventStoreSubscriptionContributed contribution, EventStoreSubscriptionDefinition effective)
    {
        var id = effective.Identifier;
        var requested = new EventStoreSubscriptionDefinition(id, contribution.SourceEventStore, contribution.EventTypes)
        {
            GenerationDelivery = contribution.GenerationDelivery,
            NamedTags = contribution.NamedTags.Select(tag => new NamedTag(new TagName(tag.Name), tag.Value)).ToArray()
        };
        var isWildcard = !effective.EventTypes.Any();
        var readinessPolicy = isWildcard ? requested with { EventTypes = [] } : requested;
        var store = storage.GetEventStore(target);
        var readiness = new EventStoreSubscriptionReadiness(store, history, new EventStoreSubscriptionObservers(grainFactory, target));
        var timeout = TimeSpan.FromSeconds(options.Value.Observers.SubscriptionReadyTimeout);
        if (await readiness.Wait(id, timeout, position, readinessPolicy) != EventStoreSubscriptionReadiness.Outcome.Ready) return false;
        return !isWildcard || await ConfirmWildcard(history, position, requested, await store.EventStoreSubscriptions.Get(id));
    }
}
