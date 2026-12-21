// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Delivery fence management for the observer.
/// </content>
public partial class Observer
{
    readonly DeliveryFences _deliveryFences = new();

    /// <inheritdoc/>
    public Task<IEnumerable<DeliveryFence>> GetDeliveryFences() => Task.FromResult(_deliveryFences.Active(_clock.GetUtcNow()));

    /// <inheritdoc/>
    public async Task ReleaseDeliveryFence(Key partition, DateTimeOffset releaseBy)
    {
        if (_deliveryFences.Release(partition, releaseBy)) await WriteStateAsync();
    }

    async Task RestoreDeliveryFences()
    {
        if (State.DeliveryFences is { } persisted)
        {
            foreach (var fence in persisted)
            {
                _deliveryFences.Hold(new(fence.Partition, fence.ReleaseBy, fence.Targets));
            }
        }
        else if (observerDefinition.State.Owner == ObserverOwner.Client)
        {
            _deliveryFences.SeedFrom(Failures, await configurationProvider.GetAbandonedDeliveryHoldForObserver(_observerKey));
        }

        State = State with { DeliveryFences = DeliveryFenceSnapshot() };
    }

    Storage.Observation.DeliveryFenceState[] DeliveryFenceSnapshot() =>
        _deliveryFences.Active(_clock.GetUtcNow()).Select(fence => new Storage.Observation.DeliveryFenceState(fence.Partition, fence.ReleaseBy, fence.Targets)).ToArray();

    async Task RecordAbandonedDeliveryFence(FailedPartition failure, FailureKind kind, DeliveryFenceContext? context)
    {
        failure.LastAttempt.DeliveryFence = context;
        if (kind != FailureKind.Timeout) return;
        if (IsClientDelivery(context))
        {
            await HoldAbandonedDelivery(failure.Partition, context);
        }
    }

    bool IsClientDelivery(DeliveryFenceContext? context) =>
        _subscription.SubscriberType.IsAssignableTo(typeof(IAmOwnedByClient)) || context is not null;

    Task<TimeSpan> GetClientDeliveryHold() =>
        _subscription.SubscriberType.IsAssignableTo(typeof(IAmOwnedByClient))
            ? configurationProvider.GetAbandonedDeliveryHoldForObserver(_observerKey)
            : Task.FromResult(TimeSpan.Zero);

    async Task<bool> CanDispatchDelivery(Key partition, AppendedEvent[] events)
    {
        if (events.Length == 0) return false;
        if (!_deliveryFences.IsHeld(partition, _clock.GetUtcNow())) return true;
        await PartitionFailed(partition, events[0].Context.SequenceNumber, ["Previous abandoned delivery is still fenced"], string.Empty);
        return false;
    }

    /// <summary>
    /// Hands a live batch whose client is paused on a debugger breakpoint over to a partition catch-up, instead of failing the partition.
    /// </summary>
    /// <remarks>
    /// The live delivery has to stop waiting within the response timeout of the call that brought the batch, but the paused
    /// handler is still running. Its original delivery stays fenced, and the catch-up waits for that fence to drain before it
    /// delivers the batch, so the batch is never delivered again while the paused handler runs.
    /// </remarks>
    /// <param name="partition">The partition the batch belongs to.</param>
    /// <param name="events">The events of the batch.</param>
    /// <param name="context">The fence of the paused delivery.</param>
    /// <returns>True if catch-up owns the batch; false if the partition must be failed as usual.</returns>
    async Task<bool> ContinuePausedDeliveryInCatchUp(Key partition, AppendedEvent[] events, DeliveryFenceContext? context)
    {
        if (context?.ReleaseBy is not { } releaseBy ||
            context.Targets is not { Count: > 0 } targets ||
            !targets.All(AbandonedDeliveryDrain.IsValid))
        {
            return false;
        }

        if (_deliveryFences.Hold(new(partition, releaseBy, targets)))
        {
            await WriteStateAsync();
        }

        LogPausedDeliveryContinuesInCatchUp(logger, partition);
        return await HandOverLargeLiveBatchToCatchUp(partition, events);
    }

    async Task HoldAbandonedDelivery(Key partition, DeliveryFenceContext? context)
    {
        var hold = await configurationProvider.GetAbandonedDeliveryHoldForObserver(_observerKey);
        if (hold <= TimeSpan.Zero) return;
        var known = context?.Targets is { Count: > 0 } targets && targets.All(AbandonedDeliveryDrain.IsValid);
        if (_deliveryFences.Hold(new(
            partition,
            known && context!.ReleaseBy is { } releaseBy ? releaseBy : _clock.GetUtcNow() + hold,
            known ? context!.Targets! : [])))
        {
            await WriteStateAsync();
        }
    }
}
