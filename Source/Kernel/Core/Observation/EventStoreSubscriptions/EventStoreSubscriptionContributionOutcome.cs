// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents the outcome of contributing to, or withdrawing a contribution from, an event store subscription.
/// </summary>
/// <param name="Accepted">Whether the change is recorded.</param>
/// <param name="Refusal">Why the change was refused, or <see cref="EventStoreSubscriptionContributionRefusal.None"/>.</param>
/// <param name="Constraints">What the live subscription is constrained by, when the refusal is <see cref="EventStoreSubscriptionContributionRefusal.Constrained"/>.</param>
/// <param name="Ready">Whether the subscription was ready within the configured wait. Always true for a withdrawal, which has nothing to wait for.</param>
public record EventStoreSubscriptionContributionOutcome(
    bool Accepted,
    EventStoreSubscriptionContributionRefusal Refusal,
    IEnumerable<EventStoreSubscriptionConstraint> Constraints,
    bool Ready)
{
    /// <summary>
    /// Creates the outcome of a refused change.
    /// </summary>
    /// <param name="refusal">Why it was refused.</param>
    /// <param name="constraints">What the subscription is constrained by, if anything.</param>
    /// <returns>The refusal outcome.</returns>
    public static EventStoreSubscriptionContributionOutcome Refused(EventStoreSubscriptionContributionRefusal refusal, params EventStoreSubscriptionConstraint[] constraints) =>
        new(false, refusal, constraints, false);

    /// <summary>
    /// Creates the outcome of a recorded change.
    /// </summary>
    /// <param name="ready">Whether the subscription is ready.</param>
    /// <returns>The accepted outcome.</returns>
    public static EventStoreSubscriptionContributionOutcome Succeeded(bool ready) => new(true, EventStoreSubscriptionContributionRefusal.None, [], ready);
}
