// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Patterns;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Patterns;
using Cratis.Chronicle.Supervision;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Placement;

namespace Cratis.Chronicle.Patterns;

/// <summary>
/// Represents an implementation of <see cref="IPatternMiner"/> backed by a <see cref="LossyCountingSketch"/> per
/// scope, owned by one activation per event store and namespace.
/// </summary>
/// <remarks>
/// <para>
/// One sketch per grouping key rather than one for everybody: a habit is a person's, and a shared sketch would let
/// a busy user's routine outvote everyone else's while making "what does this user usually do" unanswerable.
/// Whether a global sketch should exist alongside these, for org-wide behavior, is deliberately left open.
/// </para>
/// <para>
/// Mining is in memory and cheap; persisting a scope rewrites everything that currently survives for it. Doing
/// that per mined batch couples the write cost to the event rate times the size of each scope's behavior, so
/// persistence is deferred: mining marks the scope dirty, and the silo's <see cref="ISiloSupervisor"/> rewrites what the
/// interval touched on the <see cref="PatternDetection.PersistenceInterval"/> cadence. A failed flush keeps the scopes
/// dirty and answers nothing but the log - the next pass simply tries again, and rewriting a scope is idempotent.
/// A dirty scope being evicted under <see cref="PatternDetection.MaximumResidentScopes"/> is saved ahead of that cadence.
/// The activation is registered with the supervisor only while it has something to persist, so no grain timer runs
/// per namespace, and a pass that finds nothing mined for a whole interval releases the activation. Everything it
/// held was persisted, and the next batch restores it.
/// </para>
/// <para>
/// The activation dies with its silo while what survived it is persisted, so a scope acting for the first time in
/// an activation's life or returning after eviction has its established patterns restored before anything is mined -
/// a fresh sketch would hold its first events with full support, and the next flush would rewrite the scope from that,
/// wiping established behavior. A small tail of events can still be re-mined after a crash, because observer
/// progress is checkpointed in batches; that over-counts by at most the checkpoint window, and occurrences are a
/// bounded approximation.
/// </para>
/// <para>
/// The grain prefers local placement so it activates on the silo of the subscriber feeding it, keeping the call
/// per batch in-process rather than a network hop.
/// </para>
/// </remarks>
/// <param name="vocabulary">The <see cref="IFacetVocabulary"/> deciding which facets take part.</param>
/// <param name="generator">The <see cref="IFacetSetGenerator"/> expanding facets into candidate itemsets.</param>
/// <param name="storage">The <see cref="IStorage"/> to restore from and persist surviving patterns to.</param>
/// <param name="options">The <see cref="IOptions{TOptions}"/> holding the <see cref="ChronicleOptions"/>.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <param name="supervisor">The optional <see cref="ISiloSupervisor"/> that persists what mining has touched on a schedule.</param>
/// <param name="timeProvider">The optional <see cref="TimeProvider"/> that tells when mining last happened.</param>
[PreferLocalPlacement]
public class PatternMiner(
    IFacetVocabulary vocabulary,
    IFacetSetGenerator generator,
    IStorage storage,
    IOptions<ChronicleOptions> options,
    ILogger<PatternMiner> logger,
    ISiloSupervisor? supervisor = null,
    TimeProvider? timeProvider = null) : Grain, IPatternMiner
{
    readonly Dictionary<PatternGroupingKey, LossyCountingSketch> _sketches = [];
    readonly HashSet<PatternGroupingKey> _touchedScopes = [];
    readonly Dictionary<PatternGroupingKey, LinkedListNode<PatternGroupingKey>> _restoredScopes = [];
    readonly LinkedList<PatternGroupingKey> _scopesByRecency = [];
    readonly PatternDetection _configuration = options.Value.PatternDetection;
    readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    PatternMinerKey _key = PatternMinerKey.NotSet;
    DateTimeOffset _lastMined;
    bool _supervised;

    IBehaviorPatternStorage Patterns => storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).Patterns;

    TimeSpan PersistenceInterval => TimeSpan.FromSeconds(Math.Max(1, _configuration.PersistenceInterval));

    string SupervisionKey => $"pattern-miner:{_key.EventStore}:{_key.Namespace}";

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _key = PatternMinerKey.Parse(this.GetPrimaryKeyString());
        return base.OnActivateAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public override async Task OnDeactivateAsync(DeactivationReason reason, CancellationToken cancellationToken)
    {
        Unsupervise();
        await Persist();
        await base.OnDeactivateAsync(reason, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task Mine(IEnumerable<EventFeatures> features)
    {
        var mined = features.Where(feature => feature.GroupingKey.IsSpecified).ToArray();
        var batchScopes = mined.Select(feature => feature.GroupingKey).ToHashSet();

        // Every scope the batch touches is restored before anything is mined, so a restore failure part-way
        // through fails the whole batch with nothing counted - the redelivery counts nothing twice.
        await RestoreScopesActingForTheFirstTime(batchScopes);

        foreach (var feature in mined)
        {
            var facets = vocabulary.Select(feature);
            if (facets.IsEmpty)
            {
                continue;
            }

            var itemsets = generator.Generate(facets, _configuration.MaximumCombinationSize);
            var scope = feature.GroupingKey;
            _sketches[scope].Observe(itemsets, feature.Occurred);
            _touchedScopes.Add(scope);

            MarkRecentlyMined(scope);
        }

        if (_touchedScopes.Count > 0)
        {
            _lastMined = _clock.GetUtcNow();
            Supervise();
        }

        if (_sketches.Count > _configuration.MaximumResidentScopes)
        {
            await EvictLeastRecentlyMinedScopes(batchScopes);
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<BehaviorPattern>> GetSurvivingPatterns(PatternGroupingKey groupingKey) =>
        Task.FromResult<IEnumerable<BehaviorPattern>>(
            _sketches.TryGetValue(groupingKey, out var sketch)
                ? [.. Surviving(groupingKey, sketch)]
                : []);

    /// <inheritdoc/>
    public async Task Persist()
    {
        if (_touchedScopes.Count == 0)
        {
            ReleaseWhenIdle();
            return;
        }

        var scopes = _touchedScopes.ToArray();
        _touchedScopes.Clear();

        try
        {
            var patterns = Patterns;

            foreach (var scope in scopes)
            {
                await PersistScope(patterns, scope);
            }
        }
        catch (Exception ex)
        {
            // Rewriting a scope is idempotent, so scopes that did get written before the failure are simply
            // rewritten again on the next tick along with the ones that did not.
            _touchedScopes.UnionWith(scopes);
            logger.FailedPersistingPatterns(_key.EventStore, _key.Namespace, scopes.Length, ex);
        }
    }

    /// <summary>
    /// Add the context entries a restore has to synthesize, each with the frequency its patterns say it must
    /// have had.
    /// </summary>
    /// <param name="established">The persisted <see cref="BehaviorPattern">patterns</see> being restored.</param>
    /// <param name="entries">The entries being restored, keyed by itemset - contexts already among them are left alone.</param>
    /// <remarks>
    /// Only surviving patterns were persisted, but re-deriving a pattern's confidence needs the frequency of its
    /// context - the itemset without its action - and a pure context rarely survives on its own, because its
    /// confidence is just its support. Every number needed is still recoverable from what was written: confidence
    /// was frequency over context frequency, so every missing context entry is synthesized back from the patterns
    /// that reference it. Several patterns can share one context, and each names the same context frequency
    /// through its own confidence; the largest recovered answer is kept as the most precise against rounding.
    /// </remarks>
    static void SynthesizeMissingContexts(BehaviorPattern[] established, Dictionary<FacetSetKey, LossyCountingEntry> entries)
    {
        var contexts = new Dictionary<FacetSetKey, (FacetSet Context, long Frequency, BehaviorPattern Pattern)>();

        foreach (var pattern in established.Where(pattern => pattern.Facets.ConstrainsAction && pattern.Confidence.Value > 0d))
        {
            var context = pattern.Facets.WithoutActions();
            if (context.IsEmpty || entries.ContainsKey(context.Key))
            {
                continue;
            }

            var frequency = (long)Math.Round(pattern.Occurrences.Value / pattern.Confidence.Value);
            if (!contexts.TryGetValue(context.Key, out var existing) || existing.Frequency < frequency)
            {
                contexts[context.Key] = (context, frequency, pattern);
            }
        }

        foreach (var (context, frequency, pattern) in contexts.Values)
        {
            entries[context.Key] = new LossyCountingEntry(
                context,
                frequency,
                0L,
                pattern.Weight,
                pattern.FirstSeen,
                pattern.LastSeen);
        }
    }

    void Supervise()
    {
        if (_supervised || supervisor is null)
        {
            return;
        }

        var self = GrainFactory.GetGrain<IPatternMiner>(this.GetPrimaryKeyString());
        supervisor.Register(
            SupervisionKey,
            PersistenceInterval,
            async () =>
            {
                await self.Persist();
                return null;
            },
            null);
        _supervised = true;
    }

    void Unsupervise()
    {
        if (!_supervised)
        {
            return;
        }

        supervisor?.Unregister(SupervisionKey);
        _supervised = false;
    }

    void ReleaseWhenIdle()
    {
        // Nothing is waiting to be persisted. A flush asked for right after mining finds the activation busy, not idle:
        // it is released only when a whole interval has passed since the last batch, because everything it holds is in
        // storage by then and the next batch restores the scopes it needs.
        if (!_supervised || _clock.GetUtcNow() - _lastMined < PersistenceInterval)
        {
            return;
        }

        Unsupervise();
        DeactivateOnIdle();
    }

    void MarkRecentlyMined(PatternGroupingKey scope)
    {
        var recent = _restoredScopes[scope];
        _scopesByRecency.Remove(recent);
        _scopesByRecency.AddLast(recent);
    }

    async Task EvictLeastRecentlyMinedScopes(HashSet<PatternGroupingKey> batchScopes)
    {
        var evicted = 0;
        var candidate = _scopesByRecency.First;
        while (_sketches.Count > _configuration.MaximumResidentScopes && candidate is not null)
        {
            var scope = candidate.Value;
            var next = candidate.Next;
            if (!batchScopes.Contains(scope))
            {
                // Storage that fails one scope is likely to fail the next, so the pass stops rather than
                // issuing a failing write per resident scope; the next batch or flush tries again.
                if (!await TryPersistBeforeEviction(scope))
                {
                    break;
                }

                _sketches.Remove(scope);
                _restoredScopes.Remove(scope);
                _scopesByRecency.Remove(candidate);
                evicted++;
            }

            candidate = next;
        }

        if (evicted > 0)
        {
            logger.EvictedScopes(_key.EventStore, _key.Namespace, evicted);
        }
    }

    async Task<bool> TryPersistBeforeEviction(PatternGroupingKey scope)
    {
        if (!_touchedScopes.Contains(scope))
        {
            return true;
        }

        try
        {
            await PersistScope(Patterns, scope);
            _touchedScopes.Remove(scope);
            return true;
        }
        catch (Exception ex)
        {
            logger.FailedPersistingScopeForEviction(_key.EventStore, _key.Namespace, ex);
            return false;
        }
    }

    async Task PersistScope(IBehaviorPatternStorage patterns, PatternGroupingKey scope)
    {
        var surviving = (await GetSurvivingPatterns(scope)).ToArray();
        await patterns.Save(surviving);
        await patterns.RemoveAllExcept(scope, surviving.Select(pattern => pattern.Facets.Key));
    }

    async Task RestoreScopesActingForTheFirstTime(IEnumerable<PatternGroupingKey> scopes)
    {
        foreach (var scope in scopes.Where(scope => !_restoredScopes.ContainsKey(scope)))
        {
            var established = (await Patterns.GetForScope(scope)).ToArray();
            Restore(scope, established);
            _restoredScopes.Add(scope, _scopesByRecency.AddFirst(scope));
        }
    }

    /// <summary>
    /// Seed a scope with the patterns an earlier activation had established, unless the scope already holds live
    /// counts - live counts are more current than what was persisted from them, so a restore into them is ignored
    /// rather than merged.
    /// </summary>
    /// <param name="groupingKey">The <see cref="PatternGroupingKey"/> to restore.</param>
    /// <param name="established">The persisted <see cref="BehaviorPattern">patterns</see> to restore from.</param>
    void Restore(PatternGroupingKey groupingKey, BehaviorPattern[] established)
    {
        if (_sketches.ContainsKey(groupingKey))
        {
            return;
        }

        var sketch = new LossyCountingSketch(_configuration.Error, _configuration.DecayFactor);

        if (established.Length > 0)
        {
            // Support was written as frequency over observations, so the observation count the sketch had is
            // recoverable from any pattern - the largest answer is the most precise against rounding.
            var observed = established.Max(pattern => pattern.Support.Value > 0d
                ? (long)Math.Round(pattern.Occurrences.Value / pattern.Support.Value)
                : 0L);

            var entries = established.ToDictionary(
                pattern => pattern.Facets.Key,
                pattern => new LossyCountingEntry(
                    pattern.Facets,
                    pattern.Occurrences,
                    0L,
                    pattern.Weight,
                    pattern.FirstSeen,
                    pattern.LastSeen));

            SynthesizeMissingContexts(established, entries);
            sketch.Restore(entries.Values, observed);
        }

        _sketches[groupingKey] = sketch;
    }

    /// <summary>
    /// Gets the patterns of a scope that clear both thresholds.
    /// </summary>
    /// <param name="groupingKey">The <see cref="PatternGroupingKey"/> the sketch belongs to.</param>
    /// <param name="sketch">The <see cref="LossyCountingSketch"/> to read.</param>
    /// <returns>The surviving <see cref="BehaviorPattern">patterns</see>.</returns>
    /// <remarks>
    /// Confidence is read as the rule "in this context, this action follows": the frequency of the whole itemset
    /// over the frequency of the same itemset without its action facet. An itemset that names no action is pure
    /// context, and the only honest answer to "how often does this hold" is its support.
    /// </remarks>
    IEnumerable<BehaviorPattern> Surviving(PatternGroupingKey groupingKey, LossyCountingSketch sketch)
    {
        if (sketch.Observed == 0)
        {
            yield break;
        }

        foreach (var entry in sketch.Entries)
        {
            var support = (double)entry.Frequency / sketch.Observed;
            if (support < _configuration.MinimumSupport)
            {
                continue;
            }

            var confidence = ConfidenceOf(entry, sketch, support);
            if (confidence < _configuration.MinimumConfidence)
            {
                continue;
            }

            yield return new BehaviorPattern(
                groupingKey,
                entry.Itemset,
                entry.Frequency,
                confidence,
                support,
                entry.Weight,
                entry.FirstSeen,
                entry.LastSeen);
        }
    }

    double ConfidenceOf(LossyCountingEntry entry, LossyCountingSketch sketch, double support)
    {
        if (!entry.Itemset.ConstrainsAction)
        {
            return support;
        }

        var context = entry.Itemset.WithoutActions();
        if (context.IsEmpty)
        {
            return support;
        }

        var contextFrequency = sketch.GetFrequency(context.Key);
        return contextFrequency == 0 ? 0d : (double)entry.Frequency / contextFrequency;
    }
}
