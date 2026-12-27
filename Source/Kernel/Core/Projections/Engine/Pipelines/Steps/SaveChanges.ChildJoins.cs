// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

public partial class SaveChanges
{
    /// <summary>
    /// Gets the pipeline's comparer and protection steps for additional matched parent writes.
    /// </summary>
    internal (IObjectComparer Comparer, DecryptInitialState Release, EncryptChangeset Protect)? ChildJoinProtection { get; init; }

    /// <summary>
    /// Applies state-dependent mappings in one keyed write per matching root, without using the join source as a root key.
    /// </summary>
    /// <param name="projection">The root projection.</param>
    /// <param name="context">The event context with the requested mappings.</param>
    /// <returns>A task that completes after the matching parents are processed.</returns>
    /// <remarks>
    /// The changes to every parent are worked out before the first one is saved. An event that can't be applied to one of the
    /// parents is handled again, and would otherwise be applied a second time to the parents saved before it.
    /// </remarks>
    async Task SaveChildJoinParents(IProjection projection, ProjectionEventContext context)
    {
        var changedParents = new List<ProjectionEventContext>();
        foreach (var (key, updates) in await FindChildJoinParents(context))
        {
            if (await ChangeChildJoinParent(projection, context, key, updates) is { } changedParent) changedParents.Add(changedParent);
        }

        foreach (var changedParent in changedParents)
        {
            if (!await SaveChildJoinParent(projection, context, changedParent)) break;
        }
    }

    /// <summary>
    /// Looks up the holders once per distinct child join target and groups their updates by root key.
    /// </summary>
    /// <param name="context">The event and its requested ancestor mappings.</param>
    /// <returns>The updates grouped by the matched root key.</returns>
    async Task<Dictionary<Key, List<ChildJoinUpdate>>> FindChildJoinParents(ProjectionEventContext context)
    {
        var parents = new Dictionary<Key, List<ChildJoinUpdate>>();
        var matchesByTarget = new Dictionary<ArrayIndexer, IReadOnlyCollection<Key>>();
        foreach (var mappings in context.ChildJoinMappings)
        {
            if (mappings.TargetFor(context) is not { } target) continue;
            if (!matchesByTarget.TryGetValue(target, out var matches))
            {
                var lookup = new ChildRemovedFromAll(target.ArrayProperty, target.IdentifierProperty, target.Identifier, ArrayIndexers.NoIndexers);
                matchesByTarget[target] = matches = await _sink.FindKeysHoldingChild(lookup);
            }

            foreach (var key in matches.Distinct())
            {
                if (!parents.TryGetValue(key, out var updates)) parents[key] = updates = [];
                updates.Add(new(target, mappings));
            }
        }

        return parents;
    }

    /// <summary>
    /// Reads and maps an existing root without merging changes from unrelated parents. Nothing is saved.
    /// </summary>
    /// <param name="projection">The root projection.</param>
    /// <param name="context">The original event context.</param>
    /// <param name="key">The matched root's key.</param>
    /// <param name="updates">Ancestor mappings to evaluate on this root.</param>
    /// <returns>The context holding the root's changes, or null if there is nothing to save.</returns>
    async Task<ProjectionEventContext?> ChangeChildJoinParent(IProjection projection, ProjectionEventContext context, Key key, List<ChildJoinUpdate> updates)
    {
        // Persisted candidates can be stale relative to bulk state. Never materialize a missing root here.
        if (await _sink.FindOrDefault(key) is not { } state) return null;
        var comparer = ChildJoinProtection?.Comparer ?? new ObjectComparer();
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(comparer, context.Event, state);
        var parentContext = new ProjectionEventContext(key, context.Event, changeset, ProjectionOperationType.Join, NeedsInitialState: false)
        {
            GenerationDelivery = context.GenerationDelivery
        };
        if (ChildJoinProtection is { } protection) await protection.Release.Perform(projection, parentContext);

        foreach (var (target, mappings) in updates)
        {
            foreach (var indexers in mappings.FindAncestors(changeset.InitialState, target).Distinct())
            {
                changeset.SetProperties(mappings.Mappers, indexers);
            }
        }

        if (!changeset.HasChanges) return null;
        if (ChildJoinProtection is { } writeProtection) await writeProtection.Protect.Perform(projection, parentContext);
        return parentContext;
    }

    /// <summary>
    /// Saves the changes worked out for one root.
    /// </summary>
    /// <param name="projection">The root projection.</param>
    /// <param name="context">The original event context, which receives the failures of the write.</param>
    /// <param name="parentContext">The context holding the root's changes.</param>
    /// <returns>Whether processing can continue to the next parent.</returns>
    async Task<bool> SaveChildJoinParent(IProjection projection, ProjectionEventContext context, ProjectionEventContext parentContext)
    {
        try
        {
            return await SaveMainChanges(projection, parentContext, []);
        }
        finally
        {
            foreach (var failure in parentContext.FailedPartitions) context.AddFailedPartition(failure);
        }
    }

    /// <summary>
    /// Ancestor mappings to evaluate for a matched child join target.
    /// </summary>
    /// <param name="Target">The child path and identity.</param>
    /// <param name="Mappings">The ancestor and mappings receiving the event.</param>
    sealed record ChildJoinUpdate(ArrayIndexer Target, ChildJoinMappings Mappings);
}
