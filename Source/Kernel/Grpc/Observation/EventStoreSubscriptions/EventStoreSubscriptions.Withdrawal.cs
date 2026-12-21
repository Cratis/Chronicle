// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Security;
using ProtoBuf.Grpc;
using Registration = Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;
using WithdrawalDecision = Cratis.Chronicle.Observation.EventStoreSubscriptions.EventStoreSubscriptionWithdrawal;
using WithdrawalResult = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionWithdrawal;

namespace Cratis.Chronicle.Services.Observation.EventStoreSubscriptions;

internal sealed partial class EventStoreSubscriptions
{
    /// <inheritdoc/>
    public async Task<WithdrawalResult> Withdraw(WithdrawEventStoreSubscription request, CallContext context = default)
    {
        var target = request.TargetEventStore;
        EnsureNotReserved(target);
        await SystemStoreGuard.Ensure(context, new(target), StoreAccess.Append | StoreAccess.Manage, namespaceAddressed: false);

        var id = new EventStoreSubscriptionId(request.Identifier);
        var history = HistoryFor(storage.GetEventStore(target));
        var manager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(target);
        var gate = GateFor(target, request.Identifier);
        await gate.WaitAsync();
        EventStoreSubscriptionWithdrawalOutcome outcome;
        Registration? restore;
        try
        {
            (outcome, restore) = await TryWithdraw(request.Revision, context, id, (history, manager));
        }
        finally
        {
            gate.Release();
        }

        if (outcome == EventStoreSubscriptionWithdrawalOutcome.Withdrawn)
        {
            logger?.SubscriptionWithdrawn(target, request.Identifier);
            await Reconcile(target, id, manager, restore);
        }
        else
        {
            logger?.SubscriptionWithdrawalRefused(target, request.Identifier, outcome);
        }

        return new() { Outcome = outcome, Current = await ReadCurrent(target, id, (history, manager)) };
    }

    static async Task<EventStoreSubscriptionRevision?> ReadRevisionAt(
        EventStoreSubscriptionHistory history, EventStoreSubscriptionId id, EventSequenceNumber sequence, (Guid ActivationId, ulong Counter) touch)
    {
        EventStoreSubscriptionRevision? revision = null;
        await history.Read(id, (position, lifecycle) =>
        {
            if (position == sequence) revision = ToRevision(position, lifecycle, touch);
        });
        return revision;
    }

    static EventStoreSubscriptionRevision? ToRevision(
        EventSequenceNumber sequence, EventStoreSubscriptionLifecycle lifecycle, (Guid ActivationId, ulong Counter) touch) =>
        lifecycle is EventStoreSubscriptionLifecycle.Live live
            ? new()
            {
                SequenceNumber = sequence.Value,
                LifetimeStart = live.LifetimeStart.Value,
                ManagerActivationId = touch.ActivationId.ToString("D"),
                TouchCounter = touch.Counter
            }
            : null;

    static async Task<(WithdrawalDecision.Action Action, Registration? Restore)> ReadWithdrawal(
        EventStoreSubscriptionHistory history, EventStoreSubscriptionId id, EventStoreSubscriptionRevision revision)
    {
        EventStoreSubscriptionLifecycle before = new EventStoreSubscriptionLifecycle.NotLive([]);
        var committed = await history.Read(id, (position, lifecycle) =>
        {
            if (position.Value < revision.SequenceNumber) before = lifecycle;
        });
        return WithdrawalDecision.Decide(committed, before, revision.SequenceNumber, revision.LifetimeStart);
    }

    static Task AuthorizeRestoration(CallContext context, Registration? restore)
    {
        if (restore is null) return Task.CompletedTask;
        EnsureNotReserved(restore.SourceEventStore.Value);
        return SystemStoreGuard.Ensure(context, new(restore.SourceEventStore.Value), StoreAccess.Read, namespaceAddressed: false);
    }

    async Task<EventStoreSubscriptionRevision?> ReadCurrent(
        string target, EventStoreSubscriptionId id, (EventStoreSubscriptionHistory History, IEventStoreSubscriptionsManager Manager) log)
    {
        try
        {
            var touch = await log.Manager.GetTouch(id);
            var (tail, lifecycle) = await log.History.Read(id);
            return ToRevision(tail, lifecycle, touch);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The outcome is already decided and may be committed; failing here would make callers retry a done withdrawal.
            logger?.CurrentRevisionUnavailable(ex, target, id.Value);
            return null;
        }
    }

    async Task<(EventStoreSubscriptionWithdrawalOutcome Outcome, Registration? Restore)> TryWithdraw(
        EventStoreSubscriptionRevision? revision,
        CallContext context,
        EventStoreSubscriptionId id,
        (EventStoreSubscriptionHistory History, IEventStoreSubscriptionsManager Manager) log)
    {
        if (revision is null || !Guid.TryParse(revision.ManagerActivationId, out var activation))
        {
            return (EventStoreSubscriptionWithdrawalOutcome.Changed, null);
        }

        if (activation == Guid.Empty || await log.Manager.GetTouch(id) != (activation, revision.TouchCounter))
        {
            return (EventStoreSubscriptionWithdrawalOutcome.Changed, null);
        }

        var (action, restore) = await ReadWithdrawal(log.History, id, revision);
        if (action == WithdrawalDecision.Action.NotActive) return (EventStoreSubscriptionWithdrawalOutcome.NotActive, null);
        if (action == WithdrawalDecision.Action.Changed) return (EventStoreSubscriptionWithdrawalOutcome.Changed, null);

        await AuthorizeRestoration(context, restore);
        var events = WithdrawalEvents(id, restore);
        return await log.Manager.TryAppendWithdrawal(id, (revision.SequenceNumber, activation, revision.TouchCounter), events, CausedBy())
            ? (EventStoreSubscriptionWithdrawalOutcome.Withdrawn, restore)
            : (EventStoreSubscriptionWithdrawalOutcome.Changed, null);
    }

    EventToAppend[] WithdrawalEvents(EventStoreSubscriptionId id, Registration? restore) => restore is null
        ? [WithdrawalEvent(id, new EventStoreSubscriptionRemoved())]
        : [WithdrawalEvent(id, new EventStoreSubscriptionRemoved()), WithdrawalEvent(id, ToAddedEvent(restore))];

    EventToAppend WithdrawalEvent(EventStoreSubscriptionId id, object @event) =>
        new(EventSourceType.Default, id.Value, EventStreamType.All, EventStreamId.Default, @event.GetType().GetEventType(), [], serializer.Serialize(@event));
}
