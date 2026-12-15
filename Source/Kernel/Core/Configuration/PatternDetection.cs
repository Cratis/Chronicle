// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Patterns;

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Represents the configuration for pattern detection.
/// </summary>
public class PatternDetection
{
    /// <summary>
    /// Gets whether pattern capture is on for event stores and namespaces that have no entry in <see cref="Overrides"/>.
    /// </summary>
    /// <remarks>
    /// On by default. When off for a namespace nothing is subscribed, mined or persisted for it: no capture observer and no
    /// miner exist. Events appended while it is off are not captured, so a namespace that is switched on later has a gap in
    /// what it has learned. A namespace that was already capturing keeps its subscription until the observer is removed, but
    /// its subscriber discards what it receives while the capture is off.
    /// </remarks>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Gets whether pattern capture is on for a given event store or namespace, overriding <see cref="Enabled"/>.
    /// </summary>
    /// <remarks>
    /// A key is an event store name, or an event store name and a namespace name separated by a slash. The namespace entry
    /// wins over the event store entry, which wins over <see cref="Enabled"/>. Names are not case sensitive.
    /// </remarks>
    public IDictionary<string, bool> Overrides { get; init; } = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the facets that take part in the mined itemset key.
    /// </summary>
    /// <remarks>
    /// <see cref="FacetName.Year"/> and <see cref="FacetName.Month"/> are deliberately absent: they are kept on a
    /// surviving pattern for recency, but combining them multiplies the candidate space by every month the store
    /// has been running while splitting one behavior across all of them. Add them here when a deployment wants to
    /// mine seasonality and can afford the cardinality.
    /// </remarks>
    public IReadOnlyList<string> Facets { get; init; } =
    [
        FacetName.CommandType.Value,
        FacetName.InitiatorType.Value,
        FacetName.CausedByCommand.Value,
        FacetName.AggregateType.Value,
        FacetName.Day.Value,
        FacetName.TimeBucket.Value
    ];

    /// <summary>
    /// Gets the largest number of facets a mined itemset may combine.
    /// </summary>
    /// <remarks>
    /// The candidate space grows as the binomial coefficient of the facet count over this, so it is what keeps
    /// mining polynomial rather than exponential in the number of facets.
    /// </remarks>
    public int MaximumCombinationSize { get; init; } = 3;

    /// <summary>
    /// Gets the Lossy Counting error parameter, bounding how far a counted frequency may lag the true one.
    /// </summary>
    /// <remarks>
    /// With at most C candidate itemsets per event, the number of retained entries grows on the order of
    /// (C / Error) × log(1 + Error × observed events), so a smaller value buys accuracy with memory. It must be
    /// greater than zero and smaller than <see cref="MinimumSupport"/> for the guarantee to mean anything.
    /// </remarks>
    public double Error { get; init; } = 0.001;

    /// <summary>
    /// Gets the smallest share of observed events an itemset must hold to survive as a pattern.
    /// </summary>
    public double MinimumSupport { get; init; } = 0.01;

    /// <summary>
    /// Gets the smallest confidence an itemset must hold to survive as a pattern.
    /// </summary>
    public double MinimumConfidence { get; init; } = 0.5;

    /// <summary>
    /// Gets the daily decay applied to the weight of an itemset that has gone unseen.
    /// </summary>
    /// <remarks>
    /// Applied as weight multiplied by this raised to the number of days since the itemset was last seen, so a
    /// value of 1 disables decay entirely and a smaller value forgets faster.
    /// </remarks>
    public double DecayFactor { get; init; } = 0.99;

    /// <summary>
    /// Gets how many seconds pass between persisting the scopes mining has touched.
    /// </summary>
    /// <remarks>
    /// Mining is in-memory and cheap; persisting a scope rewrites everything that currently survives for it.
    /// Persisting per observed batch couples the write cost to the event rate times the size of each scope's
    /// behavior - a bulk ingest of a few thousand events becomes hundreds of thousands of storage writes, all
    /// serialized through the one activation the subscriber has. Persisting on this cadence instead bounds the
    /// cost by how many scopes were touched in the interval, no matter how many events touched them. Values at
    /// or below zero are treated as one second.
    /// </remarks>
    public int PersistenceInterval { get; init; } = 5;

    /// <summary>
    /// Gets the maximum number of grouping scopes held in memory per event store and namespace miner.
    /// </summary>
    /// <remarks>
    /// The positive limit defaults to 256 to keep hundreds of active scopes without allowing thousands of
    /// sketches to accumulate. A sample with the default facets retained about 100 MiB at this limit; actual
    /// memory depends on facet diversity and event history. Least-recently-mined scopes are persisted if dirty
    /// before being evicted. A batch that touches more scopes than the limit, or a storage failure while
    /// persisting for eviction, can temporarily exceed the limit.
    /// </remarks>
    public int MaximumResidentScopes { get; init; } = 256;

    /// <summary>
    /// Gets whether pattern capture is on for a namespace of an event store.
    /// </summary>
    /// <param name="eventStore">The name of the event store.</param>
    /// <param name="namespace">The name of the namespace.</param>
    /// <returns>True when events of the namespace are captured; otherwise false.</returns>
    public bool IsEnabledFor(string eventStore, string @namespace)
    {
        if (Overrides.TryGetValue($"{eventStore}/{@namespace}", out var forNamespace))
        {
            return forNamespace;
        }

        return Overrides.TryGetValue(eventStore, out var forEventStore) ? forEventStore : Enabled;
    }
}
