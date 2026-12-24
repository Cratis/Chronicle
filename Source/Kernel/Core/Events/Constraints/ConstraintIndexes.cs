// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Patches;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents an implementation of <see cref="IConstraintIndexes"/>.
/// </summary>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for getting the namespaces, event sequences and jobs managers.</param>
/// <param name="storage"><see cref="IStorage"/> for checking whether a namespace holds any data.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
/// <remarks>
/// Rebuilding is decided here, when the definitions are registered, rather than by each event sequence grain when it
/// notices the change. A grain only knows what changed while it is active and still holds the definitions it had
/// before, so a sequence that was inactive when a constraint was widened to cover it - the outbox after a redeploy,
/// for instance - would keep an index that is missing every value appended while it was not covered.
/// <para>
/// The event sequences of a namespace are those <see cref="IEventSequences"/> reports: the well-known sequences and
/// every other sequence that holds persisted state. A namespace that has never held any data, or a sequence with no
/// events, has no index to rebuild and is skipped.
/// </para>
/// </remarks>
[Singleton]
public class ConstraintIndexes(IGrainFactory grainFactory, IStorage storage, ILogger<ConstraintIndexes> logger) : IConstraintIndexes
{
    /// <inheritdoc/>
    public async Task RebuildStaleIndexes(
        EventStoreName eventStore,
        IReadOnlyCollection<IConstraintDefinition> previous,
        IReadOnlyCollection<IConstraintDefinition> current)
    {
        if (!current.OfType<UniqueConstraintDefinition>().Any())
        {
            return;
        }

        // Nothing may escape to the registration: the definitions are already persisted, so a retried registration
        // would see no change and never start the rebuild again.
        try
        {
            var namespaces = await grainFactory.GetGrain<INamespaces>(eventStore).GetAll();
            await Task.WhenAll(namespaces.Select(@namespace => RebuildStaleIndexes(eventStore, @namespace, previous, current)));
        }
        catch (Exception ex)
        {
            logger.FailedRebuildingStaleIndexesForEventStore(eventStore, ex);
        }
    }

    /// <inheritdoc/>
    public async Task<JobId> Reindex(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, IReadOnlyCollection<ConstraintDefinitionChange> changes)
    {
        var jobsManager = grainFactory.GetJobsManager(eventStore, @namespace);
        await RefreshConstraints(eventStore, @namespace, eventSequenceId);
        var result = await StartReindex(eventStore, @namespace, eventSequenceId, changes, jobsManager);
        return result.Match(id => id, error => throw new Operator.ConstraintReindexCouldNotBeStarted($"Constraint reindex could not be started: {error}."));
    }

    async Task RebuildStaleIndexes(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IReadOnlyCollection<IConstraintDefinition> previous,
        IReadOnlyCollection<IConstraintDefinition> current)
    {
        try
        {
            if (!await storage.GetEventStore(eventStore).GetNamespace(@namespace).HasData())
            {
                return;
            }

            var eventSequences = await grainFactory.GetEventSequences(eventStore, @namespace).GetEventSequences();
            var jobsManager = grainFactory.GetJobsManager(eventStore, @namespace);
            foreach (var eventSequenceId in eventSequences)
            {
                await RebuildStaleIndexes(eventStore, @namespace, eventSequenceId, previous, current, jobsManager);
            }
        }
        catch (Exception ex)
        {
            logger.FailedRebuildingStaleIndexes(eventStore, @namespace, ex);
        }
    }

    async Task RebuildStaleIndexes(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        IReadOnlyCollection<IConstraintDefinition> previous,
        IReadOnlyCollection<IConstraintDefinition> current,
        IJobsManager jobsManager)
    {
        // A rebuild is only asked for once, so a failure for one event sequence must not keep the others from being rebuilt.
        try
        {
            var changes = ConstraintDefinitionComparison.GetReindexChanges(previous, current, eventSequenceId);
            if (changes.Count == 0)
            {
                return;
            }

            // A successful refresh drains earlier appends; later appends maintain the new index themselves.
            // Only a tail read after that barrier can prove there is no history to rebuild.
            var refreshed = await RefreshConstraints(eventStore, @namespace, eventSequenceId);
            if (refreshed && !await HasEvents(eventStore, @namespace, eventSequenceId))
            {
                logger.SkippingReindexForEmptySequence(eventStore, @namespace, eventSequenceId);
                return;
            }

            await StartReindex(eventStore, @namespace, eventSequenceId, changes, jobsManager);
        }
        catch (Exception ex)
        {
            logger.FailedRebuildingStaleIndexesForEventSequence(eventStore, @namespace, eventSequenceId, ex);
        }
    }

    async Task<bool> HasEvents(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId)
    {
        try
        {
            var sequenceStorage = storage.GetEventStore(eventStore).GetNamespace(@namespace).GetEventSequence(eventSequenceId);
            return !(await sequenceStorage.GetTailSequenceNumber()).IsUnavailable;
        }
        catch (Exception ex)
        {
            logger.FailedCheckingForEvents(eventStore, @namespace, eventSequenceId, ex);
            return true;
        }
    }

    async Task<Result<JobId, string>> StartReindex(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, IReadOnlyCollection<ConstraintDefinitionChange> changes, IJobsManager jobsManager)
    {
        logger.StartingReindex(eventStore, @namespace, eventSequenceId);

        // Two reindexes of one constraint must not run at once: the first to finish reopens appends while the second is still rebuilding.
        var result = await jobsManager.StartReindexUnlessCovered(new(eventSequenceId, changes));
        if (result.TryGetError(out var error))
        {
            logger.FailedStartingReindex(eventStore, @namespace, eventSequenceId, error);
        }
        return result;
    }

    /// <summary>
    /// Make the event sequence validate against the current definitions before its index is rebuilt.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the event sequence belongs to.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the event sequence belongs to.</param>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> of the event sequence.</param>
    /// <returns>Whether the constraints were successfully refreshed.</returns>
    /// <remarks>
    /// An active sequence only notices a changed version on an append after its throttled check, so without this an
    /// append arriving meanwhile would still use validators that do not maintain the newly covered index - and if the
    /// rebuild had already read past it, its value would never be indexed. Refreshing first splits every append into
    /// one the sequence indexes itself (after the refresh) or one already in the log for the rebuild to read (before
    /// it). One can be both, and writing the same entry twice replaces it. The reindex handoff marks the constraint
    /// as rebuilding and folds later log events on completion, restoring live updates overwritten by the job.
    /// The scope-clear window remains while the rebuild is in progress. Should the
    /// refresh fail, the rebuild is still started - the sequence refreshes on its own
    /// within the throttle, and an index rebuilt with that window open is better than none.
    /// </remarks>
    async Task<bool> RefreshConstraints(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId)
    {
        try
        {
            await grainFactory.GetEventSequence(eventSequenceId, eventStore, @namespace).RefreshConstraints();
            return true;
        }
        catch (Exception ex)
        {
            logger.FailedRefreshingConstraints(eventStore, @namespace, eventSequenceId, ex);
            return false;
        }
    }
}
