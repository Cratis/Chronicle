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
        // A merged rehearsal comes back under the same namespace, so only a branch is remembered as removed.
        if (!scope.IsRehearsal && !_removed.Add(scope.ScopedNamespace))
        {
            return;
        }

        await storageRemover.Remove(_key.EventStore, scope);
    }

    /// <inheritdoc/>
    public Task StartRemoving(BranchScope scope) => Remove(scope);
}
