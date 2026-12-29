// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Events.Constraints;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents an implementation of <see cref="IConstraintReindexReconciler"/>.
/// </summary>
/// <param name="storage">The <see cref="IStorage"/> holding the obligations and the definitions.</param>
/// <param name="constraintIndexes">The <see cref="IConstraintIndexes"/> for starting the rebuilds.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <param name="clusterReleases">The releases the cluster runs.</param>
/// <param name="timeProvider">The optional <see cref="TimeProvider"/>.</param>
public class ConstraintReindexReconciler(
    IStorage storage,
    IConstraintIndexes constraintIndexes,
    ILogger<ConstraintReindexReconciler> logger,
    IClusterReleases? clusterReleases = null,
    TimeProvider? timeProvider = null) : Grain, IConstraintReindexReconciler
{
    /// <summary>
    /// How often to repeat the warning about a rebuild that stays owed for the same reason. A stopped job can hold one for days.
    /// </summary>
    static readonly TimeSpan _reminderInterval = TimeSpan.FromDays(1);

    readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    readonly Dictionary<(ConstraintReindexObligationId Obligation, EventStoreNamespaceName? Namespace, EventSequenceId? EventSequence, ConstraintName? Constraint), (string Reason, DateTimeOffset At)> _reported = [];

    /// <summary>
    /// What has been started for each obligation, also when that could not be stored. Otherwise every pass would start it again.
    /// </summary>
    readonly Dictionary<ConstraintReindexObligationId, ConstraintReindexCoverage> _coverage = [];

    EventStoreName EventStore => this.GetPrimaryKeyString();

    /// <inheritdoc/>
    public async Task Reconcile()
    {
        if (!ConstraintReindexObligationsFloor.IsReached(clusterReleases))
        {
            return;
        }

        // Waits for a registration in progress, so the definitions behind each of these obligations are stored if they ever will be.
        var owed = await GrainFactory.GetGrain<IConstraints>(EventStore).GetOwedReindexes();
        ForgetExceptFor(owed);
        if (owed.Count == 0)
        {
            return;
        }

        var eventStoreStorage = storage.GetEventStore(EventStore);
        var obligations = await eventStoreStorage.ConstraintReindexObligations.GetAll();

        // Read from storage, because the definitions held by the grain are outdated after a registration that stored only some.
        var definitions = (await eventStoreStorage.Constraints.GetDefinitions()).ToArray();
        foreach (var obligation in obligations.Where(_ => owed.Contains(_.Id)).OrderBy(_ => _.Created))
        {
            try
            {
                await Settle(eventStoreStorage.ConstraintReindexObligations, obligation, definitions);
            }
            catch (Exception ex)
            {
                logger.FailedSettlingObligation(EventStore, Names(obligation), ex);
            }
        }
    }

    /// <inheritdoc/>
    public async Task Cover(EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, IReadOnlyCollection<ConstraintDefinitionChange> changes)
    {
        try
        {
            var eventStoreStorage = storage.GetEventStore(EventStore);
            var obligations = await eventStoreStorage.ConstraintReindexObligations.GetAll();
            if (obligations.Count == 0)
            {
                return;
            }

            var revisions = (await eventStoreStorage.Constraints.GetDefinitions())
                .DistinctBy(_ => _.Name)
                .ToDictionary(_ => _.Name, ConstraintDefinitionComparison.ComputeRevision);
            var current = changes
                .Where(change => revisions.TryGetValue(change.Name, out var revision) && change.Revision == revision)
                .Select(change => new ConstraintIndexTarget(@namespace, eventSequenceId, change.Name))
                .ToArray();
            foreach (var obligation in obligations)
            {
                var added = current.Where(target => obligation.Constraints.Contains(target.Constraint)).Except(obligation.Covered).ToArray();
                if (added.Length > 0)
                {
                    // The next pass removes the obligation if this was the last of it.
                    await eventStoreStorage.ConstraintReindexObligations.Save(obligation with { Covered = [.. obligation.Covered, .. added] });
                }
            }
        }
        catch (Exception ex)
        {
            logger.FailedCoveringObligations(EventStore, @namespace, eventSequenceId, ex);
        }
    }

    static string Names(ConstraintReindexObligation obligation) => string.Join(", ", obligation.Constraints.Select(_ => _.Value));

    async Task Settle(IConstraintReindexObligationStorage obligations, ConstraintReindexObligation obligation, IConstraintDefinition[] definitions)
    {
        if (!_coverage.TryGetValue(obligation.Id, out var coverage) || !coverage.IsComplete)
        {
            var current = definitions.Where(_ => obligation.Constraints.Contains(_.Name)).ToArray();
            ConstraintIndexTarget[] covered = [.. obligation.Covered.Union(coverage?.Covered ?? [])];
            coverage = await constraintIndexes.RebuildOwedIndexes(EventStore, obligation.Previous, current, covered);
            _coverage[obligation.Id] = coverage;
        }

        if (coverage.IsComplete)
        {
            await obligations.Remove(obligation.Id);
            _coverage.Remove(obligation.Id);
            logger.SettledObligation(EventStore, Names(obligation));
            return;
        }

        Report(obligation, coverage.Shortfalls);
        if (coverage.Covered.Count > obligation.Covered.Count)
        {
            await obligations.Save(obligation with { Covered = coverage.Covered });
        }
    }

    void Report(ConstraintReindexObligation obligation, IEnumerable<ConstraintReindexShortfall> shortfalls)
    {
        var now = _time.GetUtcNow();
        foreach (var shortfall in shortfalls)
        {
            var key = (obligation.Id, shortfall.Namespace, shortfall.EventSequenceId, shortfall.Constraint);
            if (_reported.TryGetValue(key, out var last) && last.Reason == shortfall.Reason && now - last.At < _reminderInterval)
            {
                continue;
            }

            _reported[key] = (shortfall.Reason, now);
            logger.RebuildIsStillOwed(
                EventStore,
                shortfall.Namespace?.Value ?? "(any)",
                shortfall.EventSequenceId?.Value ?? "(any)",
                shortfall.Constraint?.Value ?? Names(obligation),
                now - obligation.Created,
                shortfall.Reason);
        }
    }

    void ForgetExceptFor(IReadOnlyCollection<ConstraintReindexObligationId> owed)
    {
        foreach (var id in _coverage.Keys.Where(id => !owed.Contains(id)).ToArray())
        {
            _coverage.Remove(id);
        }

        foreach (var key in _reported.Keys.Where(key => !owed.Contains(key.Obligation)).ToArray())
        {
            _reported.Remove(key);
        }
    }
}
