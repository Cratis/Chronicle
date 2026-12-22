// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Decides whether a contribution may be recorded against what is committed for a subscription.
/// </summary>
internal static class EventStoreSubscriptionContributionCompatibility
{
    /// <summary>
    /// The longest owner identifier accepted.
    /// </summary>
    internal const int MaxOwnerLength = 256;

    /// <summary>
    /// Represents the decision about a contribution.
    /// </summary>
    internal enum Decision
    {
        /// <summary>
        /// The contribution is refused.
        /// </summary>
        Refuse = 0,

        /// <summary>
        /// The contribution is already recorded; only touch the subscription.
        /// </summary>
        Covered = 1,

        /// <summary>
        /// Append the contribution.
        /// </summary>
        Append = 2
    }

    /// <summary>
    /// Decides what to do with a contribution.
    /// </summary>
    /// <param name="lifecycle">The folded lifecycle of the subscription.</param>
    /// <param name="contribution">The requested contribution.</param>
    /// <returns>The <see cref="Verdict"/>.</returns>
    internal static Verdict Decide(EventStoreSubscriptionLifecycle lifecycle, EventStoreSubscriptionContributed contribution)
    {
        var contributor = new EventStoreSubscriptionContributor(contribution.Contributor, contribution.Owner);
        var types = contribution.EventTypes.ToArray();
        var tags = contribution.NamedTags.ToHashSet();
        if (string.IsNullOrWhiteSpace(contribution.Owner) || contribution.Owner.Length > MaxOwnerLength) return Verdict.Refuse(EventStoreSubscriptionContributionRefusal.InvalidOwner);

        // Unlike a legacy registration, a contribution must request at least one event type.
        if (types.Length == 0) return Verdict.Refuse(EventStoreSubscriptionContributionRefusal.NoEventTypes);
        if (lifecycle is not EventStoreSubscriptionLifecycle.Live live) return Verdict.Append;

        var current = live.Definition;
        if (current.SourceEventStore != contribution.SourceEventStore) return Verdict.Refuse(EventStoreSubscriptionContributionRefusal.IdentifierInUse);
        if (current.GenerationDelivery != contribution.GenerationDelivery)
        {
            return Verdict.Refuse(EventStoreSubscriptionContributionRefusal.Constrained, EventStoreSubscriptionConstraint.GenerationDelivery);
        }

        var currentTags = current.NamedTags.Select(tag => new EventStoreSubscriptionTag(tag.Name.Value, tag.Value)).ToHashSet();
        if (!currentTags.SetEquals(tags)) return Verdict.Refuse(EventStoreSubscriptionContributionRefusal.Constrained, EventStoreSubscriptionConstraint.NamedTags);

        if (contribution.GenerationDelivery == EventGenerationDelivery.Pinned && types.Any(type => current.EventTypes.Any(existing => existing.Id == type.Id && existing.Generation != type.Generation)))
        {
            return Verdict.Refuse(EventStoreSubscriptionContributionRefusal.ConflictingPin);
        }

        return live.Contributions.TryGetValue(contributor, out var recorded) && recorded.ToHashSet().SetEquals(types) ? Verdict.Covered : Verdict.Append;
    }

    /// <summary>
    /// Represents what to do with a contribution.
    /// </summary>
    /// <param name="Action">What to do.</param>
    /// <param name="Refusal">Why the contribution is refused, when it is.</param>
    /// <param name="Constraints">What the subscription is constrained by, when it is.</param>
    internal sealed record Verdict(Decision Action, EventStoreSubscriptionContributionRefusal Refusal, IReadOnlyCollection<EventStoreSubscriptionConstraint> Constraints)
    {
        /// <summary>
        /// Gets the verdict to append the contribution.
        /// </summary>
        internal static Verdict Append { get; } = new(Decision.Append, EventStoreSubscriptionContributionRefusal.None, []);

        /// <summary>
        /// Gets the verdict that the contribution is already recorded.
        /// </summary>
        internal static Verdict Covered { get; } = new(Decision.Covered, EventStoreSubscriptionContributionRefusal.None, []);

        /// <summary>
        /// Creates a refusal.
        /// </summary>
        /// <param name="refusal">Why it is refused.</param>
        /// <param name="constraints">What the subscription is constrained by.</param>
        /// <returns>The refusal verdict.</returns>
        internal static Verdict Refuse(EventStoreSubscriptionContributionRefusal refusal, params EventStoreSubscriptionConstraint[] constraints) =>
            new(Decision.Refuse, refusal, constraints);
    }
}
