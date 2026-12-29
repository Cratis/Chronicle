// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

public partial class EventStoreSubscriptionsManager
{
    readonly Guid _activationId = Guid.NewGuid();
    readonly Dictionary<EventStoreSubscriptionId, ulong> _touches = [];

    /// <inheritdoc/>
    public Task<(Guid ActivationId, ulong Counter)> GetTouch(EventStoreSubscriptionId subscriptionId) =>
        Task.FromResult((_activationId, _touches.GetValueOrDefault(subscriptionId)));

    /// <inheritdoc/>
    public async Task<bool> TryTouch(EventStoreSubscriptionId subscriptionId, EventSequenceNumber expectedTail)
    {
        // If a withdrawal committed while a registering caller waited for this turn, it must decide again, not report a no-op.
        if (await History.TailOf(subscriptionId) != expectedTail) return false;
        _touches[subscriptionId] = checked(_touches.GetValueOrDefault(subscriptionId) + 1);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> TryAppendWithdrawal(EventStoreSubscriptionId subscriptionId, (EventSequenceNumber Tail, Guid ActivationId, ulong Counter) revision, EventToAppend[] events, Identity causedBy)
    {
        // Keep the revision check and append in the same non-interleaved turn across all silos.
        if (revision.ActivationId != _activationId || revision.Counter != _touches.GetValueOrDefault(subscriptionId)) return false;

        var result = await GrainFactory.GetSystemEventSequence(_targetEventStoreName).AppendMany(
            events, CorrelationId.New(), [], causedBy, EventStoreSubscriptionWithdrawal.ScopeFor(subscriptionId.Value, revision.Tail));
        if (result.HasConcurrencyViolations) return false;
        if (!result.IsSuccess || !result.ConcurrencyCheckPerformed)
        {
            throw new InvalidOperationException($"The event store subscription withdrawal could not be appended ({result.GetRefusalCodes()}).");
        }

        return true;
    }
}
