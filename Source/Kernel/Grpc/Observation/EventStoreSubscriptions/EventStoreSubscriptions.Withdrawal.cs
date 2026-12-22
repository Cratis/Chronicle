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
        var history = new EventStoreSubscriptionHistory(storage.GetEventStore(target), serializer, proof);
        var manager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(target);
        var gate = GateFor(target, request.Identifier);
        await gate.WaitAsync();
        EventStoreSubscriptionWithdrawalOutcome outcome;
        Registration? restore;
        try
        {
            (outcome, restore) = await TryWithdraw(request.Revision, context, (target, id), (history, manager));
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

        return new() { Outcome = outcome, Current = await ReadCurrent(context, target, id, (history, manager)) };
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
        lifecycle is EventStoreSubscriptionLifecycle.Live live && live.LastRegistrationPosition == sequence
            ? new()
            {
                SequenceNumber = sequence.Value,
                LifetimeStart = live.LifetimeStart.Value,
                ManagerActivationId = touch.ActivationId.ToString("D"),
                TouchCounter = touch.Counter
            }
            : null;

    static Task AuthorizeRestoration(CallContext context, Registration? restore)
    {
        if (restore is null) return Task.CompletedTask;
        EnsureNotReserved(restore.SourceEventStore.Value);
        return SystemStoreGuard.Ensure(context, new(restore.SourceEventStore.Value), StoreAccess.Read, namespaceAddressed: false);
    }

    async Task<bool> MayWithdraw(CallContext context, string target, EventStoreSubscriptionLifecycle lifecycle)
    {
        if (lifecycle is not EventStoreSubscriptionLifecycle.Live live) return true;
        if (live.HasRecordedCreator)
        {
            return live.Definition.Creator is { } creator && IdentifiedCaller(context) == new PrincipalKey(creator.Issuer, creator.Subject, creator.IsClient);
        }

        // For registrations without a creator, require a Manage decision even when other store access is only audited.
        var request = SystemStoreGuard.HttpContextFor(context);
        if (request is null) return context.ServerCallContext is null;
        var (_, _, decision) = await StoreCapabilityDecision.DecideCapability(request.RequestServices, request.User, WellKnownCapabilities.ManageEventStore.Value, target, null);
        return decision?.IsAllowed is true;
    }

    async Task<(WithdrawalDecision.Action Action, Registration? Restore)> ReadWithdrawal(
        EventStoreSubscriptionHistory history,
        (string Target, EventStoreSubscriptionId Id) subscription,
        EventStoreSubscriptionRevision revision,
        CallContext context)
    {
        EventStoreSubscriptionLifecycle before = new EventStoreSubscriptionLifecycle.NotLive([]);
        var committed = await history.Read(subscription.Id, (position, lifecycle) =>
        {
            if (position.Value < revision.SequenceNumber) before = lifecycle;
        });
        return await MayWithdraw(context, subscription.Target, committed.Lifecycle)
            ? WithdrawalDecision.Decide(committed, before, revision.SequenceNumber, revision.LifetimeStart)
            : (WithdrawalDecision.Action.Changed, null);
    }

    async Task<EventStoreSubscriptionRevision?> ReadCurrent(
        CallContext context, string target, EventStoreSubscriptionId id, (EventStoreSubscriptionHistory History, IEventStoreSubscriptionsManager Manager) log)
    {
        try
        {
            var touch = await log.Manager.GetTouch(id);
            var (tail, lifecycle) = await log.History.Read(id);
            return lifecycle is EventStoreSubscriptionLifecycle.Live live && live.CanWithdrawRegistrationAt(tail) && await MayWithdraw(context, target, live)
                ? ToRevision(tail, lifecycle, touch)
                : null;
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
        (string Target, EventStoreSubscriptionId Id) subscription,
        (EventStoreSubscriptionHistory History, IEventStoreSubscriptionsManager Manager) log)
    {
        var id = subscription.Id;
        if (revision is null || !Guid.TryParse(revision.ManagerActivationId, out var activation))
        {
            return (EventStoreSubscriptionWithdrawalOutcome.Changed, null);
        }

        if (activation == Guid.Empty || await log.Manager.GetTouch(id) != (activation, revision.TouchCounter))
        {
            return (EventStoreSubscriptionWithdrawalOutcome.Changed, null);
        }

        var (action, restore) = await ReadWithdrawal(log.History, subscription, revision, context);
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
