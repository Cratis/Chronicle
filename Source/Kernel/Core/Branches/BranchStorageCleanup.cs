// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Branches;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchStorageCleanup"/>.
/// </summary>
/// <param name="storageRemover">The <see cref="IBranchStorageRemover"/> deleting what a branch stored.</param>
/// <param name="storage">The <see cref="IStorage"/> holding the branch catalog.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <remarks>
/// Removals of a namespace run one at a time. The catalog asks to start one when a branch ends, and the command discarding
/// a branch asks again and waits; whichever comes second finds it removed and returns.
/// </remarks>
public class BranchStorageCleanup(IBranchStorageRemover storageRemover, IStorage storage, ILogger<BranchStorageCleanup> logger) : Grain, IBranchStorageCleanup
{
    readonly HashSet<EventStoreNamespaceName> _removed = [];
    BranchCatalogKey _key = default!;

    IBranchCatalogStorage Catalog => storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).Branches;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _key = BranchCatalogKey.Parse(this.GetPrimaryKeyString());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task Remove(BranchScope scope)
    {
        if (scope.IsRehearsal && !await IsMergedRehearsalPendingRemoval(scope))
        {
            RehearsalDiscardScope.RequireDryRun(false);
        }

        if (_removed.Contains(scope.ScopedNamespace))
        {
            return;
        }

        await storageRemover.Remove(_key.EventStore, scope);
        if (scope.IsBranch)
        {
            _removed.Add(scope.ScopedNamespace);
        }
    }

    /// <inheritdoc/>
    public async Task StartRemoving(BranchScope scope)
    {
        try
        {
            if (scope.Namespace != _key.Namespace || !(await Catalog.GetStorageRemovalPending()).Any(scope.Describes))
            {
                logger.SkippingStorageRemoval(scope.ScopedNamespace.Value);
                return;
            }

            await Remove(scope);
        }
        catch (BranchStorageRemovalFailed exception)
        {
            logger.FailedRemovingStorage(exception, scope.ScopedNamespace.Value);
        }
    }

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

    async Task<bool> IsMergedRehearsalPendingRemoval(BranchScope scope)
    {
        if (scope.Namespace != _key.Namespace)
        {
            return false;
        }

        return (await Catalog.GetStorageRemovalPending()).Any(entry => entry.IsRehearsal && entry.Status == BranchStatus.Merged && scope.Describes(entry));
    }
}
