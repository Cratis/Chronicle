// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Exception that gets thrown when the kernel refuses to record what this application needs from a source event store, because
/// another owner's live subscription to it is incompatible. Nothing is overwritten.
/// </summary>
/// <param name="sourceEventStore">The source event store.</param>
/// <param name="refusal">Why the kernel refused.</param>
/// <param name="constraints">What the live subscription is constrained by, if the kernel said.</param>
public class ImplicitSubscriptionRefused(string sourceEventStore, ContributionRefusal refusal, IReadOnlyCollection<string> constraints)
    : Exception($"The subscription to event store '{sourceEventStore}' could not be recorded: {refusal}{(constraints.Count > 0 ? $" ({string.Join(", ", constraints)})" : string.Empty)}.")
{
    /// <summary>
    /// Gets the source event store.
    /// </summary>
    public string SourceEventStore { get; } = sourceEventStore;

    /// <summary>
    /// Gets why the kernel refused.
    /// </summary>
    public ContributionRefusal Refusal { get; } = refusal;

    /// <summary>
    /// Gets what the live subscription is constrained by.
    /// </summary>
    public IReadOnlyCollection<string> Constraints { get; } = constraints;
}
