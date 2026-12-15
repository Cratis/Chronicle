// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchStorageCleanup"/>.
/// </summary>
/// <param name="storageRemover">The <see cref="IBranchStorageRemover"/> deleting what a branch stored.</param>
/// <remarks>
/// Removals of a namespace run one at a time. The catalog asks to start one when a branch ends, and the command discarding
/// a branch asks again and waits; whichever comes second finds it removed and returns.
/// </remarks>
public class BranchStorageCleanup(IBranchStorageRemover storageRemover) : Grain, IBranchStorageCleanup
{
    readonly HashSet<EventStoreNamespaceName> _removed = [];
    BranchCatalogKey _key = default!;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _key = BranchCatalogKey.Parse(this.GetPrimaryKeyString());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task Remove(BranchScope scope)
    {
        // Rehearsal storage is removed only by a merge, which calls the remover directly; reaching it here would
        // be a destructive discard, which is not yet available (Chronicle#6826).
        if (scope.IsRehearsal)
        {
            RehearsalDiscardScope.RequireDryRun(false);
        }

        if (!_removed.Add(scope.ScopedNamespace))
        {
            return;
        }

        await storageRemover.Remove(_key.EventStore, scope);
    }

    /// <inheritdoc/>
    public Task StartRemoving(BranchScope scope) => Remove(scope);

    /// <inheritdoc/>
    public async Task<RehearsalDiscardTargets> DiscardRehearsal(RehearsalName rehearsal, bool dryRun)
    {
        RehearsalDiscardScope.RequireDryRun(dryRun);
        var scope = BranchScope.ForRehearsal(_key.Namespace, rehearsal);
        var catalog = GrainFactory.GetGrain<IBranchCatalog>(_key);
        var entries = await catalog.PrepareDiscardRehearsal(rehearsal, dryRun);
        var removed = false;
        try
        {
            var otherScopes = entries.Select(entry => BranchScope.For(_key.Namespace, entry)).ToArray();
            var targets = await storageRemover.DiscardRehearsal(_key.EventStore, scope, otherScopes, dryRun);
            removed = !dryRun;
            return targets;
        }
        finally
        {
            if (!dryRun)
            {
                await catalog.DiscardRehearsal(rehearsal, removed);
            }
        }
    }
}
